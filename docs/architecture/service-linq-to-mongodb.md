# Service Specification — LinqToMongoDB

**Status:** Draft
**Date:** 2026-03-08
**Owner:** TBD
**Repo:** TBD
**Stack:** .NET 8 / C# / MongoDB.Driver ≥ 2.19.0

---

## 1. Identity & Bounded Context

**Purpose:** Translate .NET LINQ expression trees into the optimal MongoDB driver call at runtime, eliminating the need for hand-authored `FilterDefinition<T>`, `PipelineDefinition<T,TResult>`, and `BsonDocument` aggregation pipelines.

**Bounded context:** Query Translation — the single concern of converting a LINQ query into a MongoDB driver execution without any involvement in connection management, authentication, schema design, or write operations.

**Responsibilities:**
- Accept `IQueryable<T>` queries via a `MongoQueryable<T>` wrapper that implements `IQueryProvider`.
- Accept raw `Expression<Func<T, bool>>` and related expression trees via the `MongoTranslator` static escape hatch.
- Traverse LINQ expression trees and produce a typed Intermediate Representation (IR) node hierarchy (ADR 0001).
- Run the `QueryPlanner` to select the optimal MongoDB driver execution strategy: `Find`, `Aggregate`, or scalar (`CountDocuments`, `Distinct`).
- Apply IR rewrite rules (e.g. `$match` hoisting before `$sort`, consecutive `$project` collapsing).
- Build typed `FilterDefinition<T>`, `SortDefinition<T>`, `ProjectionDefinition<T>`, and `PipelineDefinition<T,TResult>` via the Infrastructure layer and dispatch async driver calls.
- Emit `System.Diagnostics.Activity` spans for every translation + execution cycle, tagged with `db.system=mongodb` per OpenTelemetry semantic conventions.
- Enforce `TranslationTimeoutMs` and `MaxExpressionDepth` safety guards to prevent resource exhaustion on pathological inputs.
- Provide an opt-in `ILinqToMongoDbDiagnostics` sink so consumers can inspect the translated query plan.

**Out of scope:**
- Write operations (Insert, Update, Delete, Replace) — read-only translation only in v1.
- MongoDB connection management, authentication, or pooling — the consumer provides `IMongoCollection<T>`.
- Transport security (TLS, mTLS) — delegated to MongoDB.Driver and the consumer's infrastructure.
- Schema design, migrations, or collection management.
- Full LINQ operator set beyond the v1 scope defined in ADR 0003 (`Join`, `SelectMany`, `Aggregate` with seed, `Zip`, `Intersect`, `Union`, `Except` deferred to v2).
- GridFS, change streams, or server-side sessions.
- Hosting as an HTTP service, background worker, or any deployed process — this is a library (NuGet package) only.

---

## 2. Hexagonal Layer Breakdown

### Domain (`LinqToMongoDB.Domain`) — innermost; no framework, ORM, or I/O dependencies

**Key entities / types:**

| Type | Kind | Responsibility |
|---|---|---|
| `QueryIR` | Aggregate root | The complete IR for a single query: filter, projections, sorts, pagination, group stages, and terminal type. |
| `FilterNode` | IR node | Represents a predicate: `EqualNode`, `GreaterThanNode`, `AndNode`, `OrNode`, `NotNode`, `InNode`, `ContainsNode`, etc. |
| `ProjectionNode` | IR node | Field inclusion/exclusion and computed projections. |
| `SortNode` | IR node | Sort key + direction. Ordered list (primary → secondary). |
| `PaginationNode` | IR node | `Limit` and `Skip` values. |
| `GroupNode` | IR node | Single-key `GroupBy` with accumulator list (`Count`, `Sum`, `Min`, `Max`, `Average`). |
| `TerminalKind` | Enum | `ToList`, `First`, `FirstOrDefault`, `Single`, `SingleOrDefault`, `Count`, `LongCount`, `Any`, `Distinct`. |
| `FieldReference` | Value object | A field path string (dot-notation) resolved from a member-access expression. |
| `ConstantValue` | Value object | A typed constant extracted from a `ConstantExpression` node, with PII-safe string representation. |
| `LinqTranslationException` | Exception | Thrown for unsupported expression nodes; message sanitises literal values by default. |
| `NotSupportedLinqOperatorException` | Exception | Thrown for operators outside the v1 scope (ADR 0003); message includes operator name and planned version. |
| `LinqToMongoDbOptions` | Value object | `TranslationTimeoutMs` (default: 500), `MaxExpressionDepth` (default: 64), `IncludeValuesInDiagnostics` (default: false). |

**Key domain rules / invariants:**
- `QueryIR` is immutable once constructed — no mutation after the visitor completes.
- `FieldReference` paths are validated against a maximum depth of `MaxExpressionDepth` before traversal proceeds.
- `ConstantValue` never serialises raw values in `ToString()` unless `IncludeValuesInDiagnostics` is `true` — this is enforced in the domain, not left to callers.
- `GroupNode` supports exactly one group key in v1; a `GroupNode` with multiple keys throws `NotSupportedLinqOperatorException`.
- `TerminalKind.Single` and `TerminalKind.SingleOrDefault` add an implicit `Limit(2)` to the translated query to enable correct multi-result detection without a full collection scan.

### Application (`LinqToMongoDB.Application`) — orchestrates domain; depends only on domain types

**Key use cases:**

| Use case | Description |
|---|---|
| `TranslateQuery` | Accepts a `System.Linq.Expressions.Expression` + `LinqToMongoDbOptions`, invokes the `LinqExpressionVisitor` to produce a `QueryIR`, enforces `MaxExpressionDepth` and `TranslationTimeoutMs`, returns the IR. |
| `PlanQuery` | Accepts a `QueryIR`, applies rewrite rules (`MatchHoistingRule`, `ProjectCollapsingRule`), and returns a `QueryPlan` with `ExecutionStrategy` (`Find` | `Aggregate` | `Scalar`). |
| `BuildDiagnosticsPayload` | Accepts a `QueryPlan` and produces a `DiagnosticsPayload` (safe string form of the IR + strategy + duration) for delivery to `ILinqToMongoDbDiagnostics`. |

**Expression visitor — implicit conversion handling:**

The `LinqExpressionVisitor` handles `UnaryExpression(ExpressionType.Convert)` nodes that the C# compiler inserts automatically for implicit numeric widening (e.g. comparing `decimal Amount` to an `int` literal such as `o.Amount > 50` produces `Convert(Constant(50, Int32), Decimal)` in the expression tree):

- **`VisitConstant`**: When the expression passed is a `Convert`-wrapped constant, the visitor compiles and evaluates the subexpression (`Expression.Lambda(convertExpr).Compile().DynamicInvoke()`) to obtain the correctly typed value. This ensures `ConstantValue` is created with the widened type (`Decimal`, `Int64`, `Double`, etc.) rather than the original narrower type, so the generated MongoDB filter uses the correct BSON type.
- **`VisitMember`**: When the expression is a `Convert`-wrapped member access, the visitor unwraps the inner `MemberExpression` and proceeds normally. This handles edge cases where the compiler wraps property access in a conversion node for type compatibility.

**Rewrite rules (applied in order):**
1. `MatchHoistingRule` — moves `FilterNode` stages as early as possible in the pipeline (before `$sort`, `$project`).
2. `ProjectCollapsingRule` — merges consecutive `ProjectionNode` stages into one `$project` stage.
3. `LimitSkipOrderRule` — enforces that `$skip` always precedes `$limit` when both are present.

### Infrastructure (`LinqToMongoDB.Infrastructure`) — outer; owns all MongoDB.Driver references

**Adapters:**

| Adapter | Responsibility |
|---|---|
| `FindExecutor<T>` | Converts a `QueryPlan` with `ExecutionStrategy.Find` into a `FilterDefinition<T>` + `SortDefinition<T>` + `ProjectionDefinition<T>` and calls `IMongoCollection<T>.FindAsync(...)`. Returns `IAsyncCursor<T>`. |
| `AggregateExecutor<T, TResult>` | Converts a `QueryPlan` with `ExecutionStrategy.Aggregate` into a `PipelineDefinition<T, TResult>` and calls `IMongoCollection<T>.AggregateAsync(...)`. Returns `IAsyncCursor<TResult>`. |
| `ScalarExecutor<T>` | Converts `ExecutionStrategy.Scalar` plans into `CountDocumentsAsync`, `Find(...).Limit(1)`, or `DistinctAsync` calls. Returns `Task<TScalar>`. |
| `FilterDefinitionBuilder<T>` | Maps `FilterNode` hierarchy → `FilterDefinition<T>` using `Builders<T>.Filter`. |
| `SortDefinitionBuilder<T>` | Maps `SortNode` list → `SortDefinition<T>` using `Builders<T>.Sort`. |
| `PipelineStageBuilder<T>` | Maps IR stage nodes → `PipelineStageDefinition` objects. |
| `ActivitySource` | Emits `System.Diagnostics.Activity` spans wrapping the translate + execute cycle. |

### Facade / Public API (`LinqToMongoDB`) — composition root; public NuGet surface

**Entry points:**

| Entry point | Type | Description |
|---|---|---|
| `IMongoCollection<T>.AsLinqQueryable(options?)` | Extension method | Returns `MongoQueryable<T>` (implements `IQueryable<T>`). Primary consumer surface. |
| `MongoQueryable<T>` | Class | Implements `IQueryable<T>` + `IQueryProvider`. Intercepts LINQ method chains; dispatches to Application + Infrastructure on materialisation. |
| `MongoTranslator.Filter<T>(expr, options?)` | Static method | Translates `Expression<Func<T,bool>>` → `FilterDefinition<T>` without executing. |
| `MongoTranslator.Pipeline<T,TResult>(queryable, options?)` | Static method | Translates an `IQueryable<T>` → `PipelineDefinition<T,TResult>` without executing. |
| `MongoQueryableExtensions.ToListAsync<T>(ct)` | Extension method | Materialises query into `List<T>`. |
| `MongoQueryableExtensions.FirstOrDefaultAsync<T>(ct)` | Extension method | Materialises first result or default. |
| `MongoQueryableExtensions.CountAsync<T>(ct)` | Extension method | Returns `long` count. |
| `MongoQueryableExtensions.AnyAsync<T>(ct)` | Extension method | Returns `bool`. |
| `MongoQueryableExtensions.ForEachAsync<T>(action, ct)` | Extension method | Streams results via `IAsyncCursor<T>`. |
| `LinqToMongoDbOptions` | Configuration record | `TranslationTimeoutMs`, `MaxExpressionDepth`, `IncludeValuesInDiagnostics`, `DiagnosticsSink`. |

> **Dependency rule:** `LinqToMongoDB` (facade) → `LinqToMongoDB.Application` + `LinqToMongoDB.Infrastructure`. `LinqToMongoDB.Application` → `LinqToMongoDB.Domain` only. `LinqToMongoDB.Infrastructure` → `LinqToMongoDB.Application` + `LinqToMongoDB.Domain` + `MongoDB.Driver`. `LinqToMongoDB.Domain` → .NET BCL only. No circular dependencies. This is enforced by `<ProjectReference>` constraints in `.csproj` files.

---

## 3. External Dependencies & Resilience

### Synchronous dependencies

This library performs no network I/O itself. All network I/O is delegated to MongoDB.Driver via the `IMongoCollection<T>` instance provided by the consumer. Timeout, retry, and circuit breaker for MongoDB connections are the consumer's responsibility.

The library enforces a single in-process safety constraint:

| Safety guard | Type | Default | Purpose |
|---|---|---|---|
| `TranslationTimeoutMs` | `CancellationToken` timeout on translation | 500 ms | Abort translation of pathologically complex expression trees before they exhaust CPU. |
| `MaxExpressionDepth` | Pre-traversal depth check | 64 levels | Reject deeply nested expressions that would cause stack overflow during recursive visitor traversal. |

### Consumed events

None. This library is not event-driven.

### Published events

None. This library publishes no domain events.

---

## 4. Data Ownership

**Data store:** None. This library holds no persistent state. All objects are request-scoped and garbage-collected after query materialisation.

**Schema ownership:** N/A.

**Migration tool:** N/A.

**GDPR / compliance:**
- The library never persists, logs, or transmits consumer data.
- `ConstantValue` objects (extracted from LINQ predicates, e.g. `x.Age > 18` → `18`) are held in-memory only for the duration of translation.
- `IncludeValuesInDiagnostics: false` (default) ensures constant values never appear in diagnostics output, exception messages, or `Activity` tags.
- Retention: N/A — no data store.
- Right-to-erasure / right-to-portability: N/A.

---

## 5. Observability

### Health Endpoints

This is a NuGet library — it exposes no HTTP endpoints, including health endpoints. The consuming application is responsible for its own health probes. If the library fails to translate a query, it throws a typed exception (`LinqTranslationException`, `NotSupportedLinqOperatorException`) which the consuming application's health/monitoring layer can observe.

### Metrics

The library emits no Prometheus metrics directly. It provides the following integration points for consumers to instrument:

- **`System.Diagnostics.Activity`** spans on the ambient `ActivitySource` named `LinqToMongoDB` — consumed automatically by any OpenTelemetry SDK configured in the host application.
- **`ILinqToMongoDbDiagnostics` sink** — called after each translation+execution cycle with: original expression (string), translated query (BsonDocument), `ExecutionStrategy`, translation duration (ticks), execution duration (ticks), and exception (if any).

Consumers who want per-query metrics (translation latency histogram, translation error counter) should instrument the `ILinqToMongoDbDiagnostics` sink or subscribe to the `ActivitySource`.

### Distributed Tracing

**Stack:** `System.Diagnostics.ActivitySource` (OpenTelemetry-compatible). No direct OTel SDK dependency in the library — the host application wires up the OTel SDK and the `LinqToMongoDB` `ActivitySource` is picked up automatically.

**ActivitySource name:** `LinqToMongoDB`

**Spans emitted per query:**

| Span name | Parent | Key attributes |
|---|---|---|
| `linq_to_mongodb.translate` | Ambient (caller's trace) | `db.system=mongodb`, `linq.operator_count`, `linq.expression_depth`, `linq.execution_strategy` |
| `linq_to_mongodb.execute` | `linq_to_mongodb.translate` | `db.system=mongodb`, `db.operation` (`find`\|`aggregate`\|`count_documents`\|`distinct`), `db.mongodb.collection` |

**Attribute rules:**
- `db.statement` (translated BSON query): emitted only when `IncludeValuesInDiagnostics: true`. Default: omitted.
- No consumer PII in any span attribute at any time.
- W3C Trace Context (`traceparent`/`tracestate`) propagation is the responsibility of the host application's OTel SDK configuration — the library uses the ambient `Activity.Current` and does not create root spans.

### Structured Logging

The library has no logging framework dependency. It does not emit log entries. Consumers who need query-level logging should use the `ILinqToMongoDbDiagnostics` sink and write to their own logger.

**Exception logging guidance for consumers:**

```json
{
  "timestamp": "...",
  "level": "ERROR",
  "service": "<consumer-service>",
  "event": "linq_translation_failed",
  "operator": "GroupBy",
  "expression_depth": 12,
  "error_type": "NotSupportedLinqOperatorException",
  "message": "LINQ operator 'GroupBy' with compound key is not supported in v1. Planned for v2."
}
```

No literal values from the query predicate should appear in log entries unless `IncludeValuesInDiagnostics` is explicitly enabled.

### SLOs

This is a library — SLOs are defined by the consuming application, not the library itself. However, the library provides the following performance targets as guidance for consumer SLO budgeting:

| Operation | Target (p99) | Notes |
|---|---|---|
| Expression tree translation | < 5 ms | For expression trees up to `MaxExpressionDepth` (64). Measured in unit benchmarks. |
| `FilterDefinition<T>` build | < 1 ms | Infrastructure layer, no I/O. |
| `PipelineDefinition<T,TResult>` build | < 2 ms | Infrastructure layer, no I/O. |

These targets are validated in the `LinqToMongoDB.Benchmarks` project (BenchmarkDotNet) on every release.

### Dashboards & On-Call

N/A for the library itself. Consuming applications should include `linq_to_mongodb.*` span data in their own service dashboards.

---

## 6. Security Requirements

**Authentication:** N/A — library has no auth surface. The consumer provides the authenticated `IMongoCollection<T>`.

**Authorization:** N/A — the library performs no access control. Consumers are responsible for ensuring the `IMongoCollection<T>` they supply is scoped to the correct database, collection, and user permissions.

**Secrets:** None. The library handles no connection strings, credentials, tokens, or keys.

**PII / sensitive data handling:**

| Risk | Mitigation |
|---|---|
| Consumer predicate values (e.g. `Where(x => x.Email == "user@example.com")`) captured in `ConstantValue` IR nodes | `ConstantValue.ToString()` returns `"<redacted>"` by default. Values only exposed when `IncludeValuesInDiagnostics: true`. |
| Translated BSON query (contains literal predicate values) emitted in `Activity` spans | `db.statement` attribute omitted by default. Opt-in via `IncludeValuesInDiagnostics`. |
| Exception messages surfacing predicate literals | `LinqTranslationException` and `NotSupportedLinqOperatorException` never include predicate values in the message by default. |
| Pathological expressions causing CPU/memory exhaustion (DoS) | `TranslationTimeoutMs` (500 ms) and `MaxExpressionDepth` (64) enforced before traversal begins. |

**Threat model:** See `docs/architecture/system-linq-to-mongodb.md` §7 for the STRIDE outline. Full `docs/threat-model.md` required before the package is published to a public NuGet feed.

---

## 7. ADR Checklist

All ADRs for this library have been completed prior to implementation. No further ADRs are outstanding.

| ADR | File | Status |
|---|---|---|
| 0001 — Custom IR node hierarchy | docs/adr/0001-intermediate-representation-design.md | Proposed |
| 0002 — IQueryable + IQueryProvider primary surface | docs/adr/0002-linq-provider-strategy.md | Proposed |
| 0003 — Scoped v1 operator set | docs/adr/0003-supported-operator-set-v1.md | Proposed |
| 0004 — Multi-target netstandard2.1 + net8.0 | docs/adr/0004-target-framework-monikers.md | Proposed |
| 0005 — MongoDB.Driver floor 2.19.0 | docs/adr/0005-mongodb-driver-version-floor.md | Proposed |
| 0006 — Async-only execution API | docs/adr/0006-async-only-public-api.md | Proposed |

---

## 8. Links

- System spec: [docs/architecture/system-linq-to-mongodb.md](docs/architecture/system-linq-to-mongodb.md)
- Public API spec: docs/api/linq-to-mongodb-api.md — run `/spec-api` to generate
- Event contracts: none — library publishes no events
- ADRs: [docs/adr/](docs/adr/)
- Threat model: docs/threat-model.md (required before public NuGet publish)
- CI/CD spec: docs/cicd/linq-to-mongodb-pipeline.md — run `/spec-cicd` to generate
- Deployment spec: docs/cicd/linq-to-mongodb-deployment.md — run `/spec-deployment` to generate
- Resilience spec: docs/architecture/linq-to-mongodb-resilience.md — run `/spec-resilience` to generate
