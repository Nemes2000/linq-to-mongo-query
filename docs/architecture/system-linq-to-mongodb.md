# System Specification — LinqToMongoDB

**Status:** Draft
**Date:** 2026-03-08
**Owner:** TBD
**SLA targets:** N/A — library package, no uptime SLA · Query translation latency: < 5 ms per expression tree · RPO: N/A · RTO: N/A

---

## 1. Purpose & Scope

**Problem statement:** .NET developers using MongoDB must hand-author `FilterDefinition<T>`, `BsonDocument` aggregation pipelines, and `ProjectionDefinition<T>` objects using the MongoDB Driver fluent API. This is verbose, error-prone, and bypasses the type safety and composability of LINQ. `LinqToMongoDB` solves this by accepting standard `IQueryable<T>` and `Expression<Func<T, bool>>` trees and translating them — at runtime — into the optimal MongoDB driver call or aggregation pipeline, fully preserving C# type safety.

**Bounded contexts included:**
- **Expression Translation** — Parses .NET `Expression` trees and maps each node to an equivalent MongoDB query construct (filter, projection, sort, group, unwind, lookup).
- **Query Optimisation** — Selects the best-matching MongoDB driver method (`Find`, `Aggregate`, `CountDocuments`, `Distinct`, etc.) for a given translated query, and applies rewrite rules to minimise pipeline stages.
- **Driver Execution** — Wraps translated definitions in typed `IMongoCollection<T>` calls and returns `IAsyncCursor<T>`, `IFindFluent<T,T>`, or scalar results.

**Out of scope:**
- Schema migrations or collection management
- Write operations (Insert, Update, Delete, Replace) — read-only translation only in v1
- Full MongoDB aggregation operators not representable in LINQ (e.g. `$lookup` with pipeline, `$facet`, `$graphLookup`)
- GridFS or change stream operations
- Connection management, authentication, or pooling configuration
- Hosting as a service or HTTP API — this is a library (NuGet package) only

---

## 2. Service Map

This system is a single reusable **NuGet library**, not a set of deployed services. Its internal layering is described below using the Clean Architecture vocabulary from the project rules.

| Component (project) | Bounded context | Stack | Repo | Owner |
|---|---|---|---|---|
| `LinqToMongoDB.Domain` | Expression Translation | .NET 8 / C# — no framework deps | TBD | TBD |
| `LinqToMongoDB.Application` | Query Optimisation | .NET 8 / C# — Domain only | TBD | TBD |
| `LinqToMongoDB.Infrastructure` | Driver Execution | .NET 8 / C# / MongoDB.Driver 2.x | TBD | TBD |
| `LinqToMongoDB` (facade) | Public API surface | .NET 8 / C# | TBD | TBD |
| `LinqToMongoDB.Tests.Unit` | All | xUnit / Moq | TBD | TBD |
| `LinqToMongoDB.Tests.Integration` | Driver Execution | xUnit / Testcontainers (mongo image) | TBD | TBD |

**Architecture style:** Clean / Hexagonal within the library. Domain has zero external dependencies. Infrastructure owns all MongoDB.Driver references. The public facade (`LinqToMongoDB`) composes all layers and is the only project end-users reference.

**Service mesh / API gateway:** N/A — library, no network communication.

---

## 3. Dependency Graph

```
Consumer application
        │
        ▼
  LinqToMongoDB  (public facade / NuGet package)
        │
        ├──► LinqToMongoDB.Application  (query optimiser, plan builder)
        │           │
        │           └──► LinqToMongoDB.Domain  (expression visitor, IR nodes)
        │                       │
        │                       └──► .NET BCL (System.Linq.Expressions, System.Collections)
        │
        └──► LinqToMongoDB.Infrastructure  (MongoDB.Driver adapter)
                    │
                    ├──► LinqToMongoDB.Application
                    └──► MongoDB.Driver (external)
```

### External dependencies

| System | Type | Criticality | Fallback behaviour |
|---|---|---|---|
| MongoDB.Driver (NuGet) | Package dependency | Critical | None — library cannot function without it. Minimum supported version pinned in .csproj. |
| .NET BCL (System.Linq.Expressions) | Runtime | Critical | None — targets .NET 8+. |
| Testcontainers.MongoDB | Dev/test only | Non-critical | Integration tests skip if Docker daemon unavailable (via `[Fact(Skip=...)]` guard). |

---

## 4. Data Flow

This library operates entirely in-process. "Data flows" describe the translation pipeline for a consumer's query, not network flows.

1. **LINQ Expression → MongoDB FilterDefinition (simple query)**
   - Consumer writes `collection.AsQueryable().Where(x => x.Age > 18).OrderBy(x => x.Name).Take(10)`.
   - Facade receives the `IQueryable<T>` and extracts the `Expression` tree.
   - `ExpressionVisitor` in Domain traverses the tree, producing an **Intermediate Representation (IR)** of filter predicates, sort keys, and limit/skip values.
   - Application layer `QueryPlanner` inspects the IR and selects `Find` as the optimal driver call (no grouping, no multi-collection join).
   - Infrastructure `FindExecutor` builds `FilterDefinition<T>`, `SortDefinition<T>`, and passes them to `IMongoCollection<T>.Find(...)`.
   - Returns `IFindFluent<T, T>` to the consumer.

2. **LINQ Expression → Aggregation Pipeline (grouped/projected query)**
   - Consumer writes a `GroupBy`, `Select` with computed fields, or `Join` across collections.
   - IR produced by Domain contains `GroupStage`, `ProjectStage`, or `LookupStage` nodes.
   - `QueryPlanner` selects `Aggregate` as the driver call. Rewrite rules collapse redundant `$project` stages.
   - Infrastructure `AggregateExecutor` builds a `PipelineDefinition<T, TResult>` and calls `IMongoCollection<T>.Aggregate(...)`.
   - Returns `IAsyncCursor<TResult>`.

3. **Scalar LINQ terminal → MongoDB scalar call**
   - Consumer calls `.Count()`, `.Any()`, `.First()`, `.FirstOrDefault()`.
   - IR terminal node type (`Count`, `Any`, `First`) is detected by `QueryPlanner`.
   - Infrastructure maps to `CountDocumentsAsync`, `Find(...).Limit(1)`, etc.
   - Returns scalar or single document.

4. **Unsupported expression → diagnostic exception**
   - Any expression node not in the supported operator set produces a `LinqTranslationException` with the unsupported node type and a description, before any driver call is made.

### Data ownership summary

| Entity | Owner | Storage | PII |
|---|---|---|---|
| Expression tree (in-process) | Consumer application | In-memory (transient) | Potentially — consumer's domain data; library never logs or persists it |
| Translated IR nodes | LinqToMongoDB.Domain | In-memory (transient) | No |
| MongoDB query definitions | LinqToMongoDB.Infrastructure | In-memory (transient) | No |

No persistence layer exists within this library. All state is request-scoped and garbage-collected after the query completes.

---

## 5. Event Topology

This library is not event-driven and publishes no domain events. There is no messaging broker, topic, or DLQ.

If the consuming application uses an outbox or event-sourcing pattern, `LinqToMongoDB` may be used to query event store collections, but that is the consumer's responsibility.

---

## 6. Cross-Cutting Concerns

### Authentication & Authorisation
- Not applicable at library level. Authentication and connection credentials are the consumer's responsibility and are passed in the `IMongoCollection<T>` or `IMongoDatabase` reference.
- The library must never log, store, or transmit connection strings, credentials, or collection data.

### Transport Security
- Not applicable. The library makes no network calls itself. The MongoDB.Driver connection (TLS, mTLS, etc.) is configured by the consumer.

### Observability
- The library exposes an optional `ILinqToMongoDbDiagnostics` interface. Consumers may register a diagnostics sink to receive:
  - The original LINQ expression (string representation)
  - The translated MongoDB query/pipeline (as a `BsonDocument`)
  - Translation duration (stopwatch ticks)
  - Selected execution strategy (`Find` | `Aggregate` | `Scalar`)
- Default diagnostics sink: no-op. No logging framework dependency in the library itself.
- Integration with `System.Diagnostics.Activity` (OpenTelemetry): translation creates a child `Activity` on the ambient context if one exists, tagged with `db.system=mongodb` and `db.operation` per OpenTelemetry semantic conventions.

### Resilience baseline
- The library performs no I/O and holds no persistent connections — resilience (retry, circuit breaker, timeout) is delegated entirely to MongoDB.Driver and the consumer's infrastructure.
- Translation itself is deterministic and CPU-bound; no retry or circuit breaker is needed within the library.
- Translation must complete within a bounded time. A configurable `TranslationTimeoutMs` option (default: 500 ms) cancels translation via `CancellationToken` if the expression tree is pathologically complex.

### Secrets
- No secrets are handled by the library. Zero.

---

## 7. Threat Model Outline (STRIDE)

Full threat model required at `docs/threat-model.md` before any consuming service goes to production.

| Threat | Surface | Mitigation |
|---|---|---|
| Spoofing | N/A — library has no auth surface | N/A |
| Tampering | Expression tree manipulation by hostile consumer code | Library is in-process; consumer controls the host. Document that only trusted code should construct expressions passed to the library. |
| Repudiation | Translated queries not audited | Consumer's diagnostics sink should log translated queries if audit is required. Library provides the hook; enforcement is the consumer's responsibility. |
| Information Disclosure | Exception messages may include expression tree fragments (field names, literal values) | `LinqTranslationException` must sanitise values in the message by default. Opt-in `IncludeValuesInDiagnostics` flag for development. |
| Denial of Service | Pathologically large or deeply nested expression trees causing excessive CPU/memory during translation | `TranslationTimeoutMs` and `MaxExpressionDepth` limits enforced before traversal. Configurable, with safe defaults. |
| Elevation of Privilege | N/A — no privilege boundary exists within the library | N/A |

---

## 8. ADR Triggers

These decisions require a `/spec-adr` before implementation begins:

- [ ] **Intermediate Representation design** — whether to use a custom IR node hierarchy vs. directly building `BsonDocument` / `FilterDefinitionBuilder` during tree traversal
- [ ] **LINQ provider strategy** — implement `IQueryProvider` / `IQueryable<T>` vs. accept raw `Expression<Func<T, bool>>` only vs. both
- [ ] **Supported operator set for v1** — which LINQ operators are in scope (Where, Select, OrderBy, GroupBy, Take, Skip, Any, Count, First, FirstOrDefault, Distinct, Join) and which are deferred
- [ ] **Target framework monomials** — `net8.0` only vs. `netstandard2.1` + `net8.0` multi-targeting for broader ecosystem compatibility
- [ ] **MongoDB.Driver version floor** — minimum version to support (2.x vs. 3.x breaking API changes)
- [ ] **Async-only vs. sync+async public API** — whether to expose synchronous `Translate` overloads or force async-only

---

## 9. Downstream Specs Required

Create the following specs to complete this system design:

**Service specs** (library component specs — `/spec-service`):
- [ ] docs/architecture/service-linq-to-mongodb.md — full library component spec (bounded context, layers, dependencies, observability, security)

**API specs** — this is a NuGet library, not a REST service. A public C# API surface spec is still required:
- [ ] docs/api/linq-to-mongodb-api.md — public type surface, method signatures, extension points, versioning policy

**Event contracts** (`/spec-event`):
- [ ] None — this library publishes no domain events.

**ADRs** (one per decision above — `/spec-adr`):
- [ ] docs/adr/0001-intermediate-representation-design.md
- [ ] docs/adr/0002-linq-provider-strategy.md
- [ ] docs/adr/0003-supported-operator-set-v1.md
- [ ] docs/adr/0004-target-framework-monikers.md
- [ ] docs/adr/0005-mongodb-driver-version-floor.md
- [ ] docs/adr/0006-async-only-vs-sync-async-api.md
