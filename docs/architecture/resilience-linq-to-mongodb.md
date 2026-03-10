# Resilience & Caching Specification — LinqToMongoDB

**Status:** Draft
**Date:** 2026-03-08
**Owner:** TBD
**Covers:** LinqToMongoDB (NuGet library)

---

## 1. Scope & Objectives

**Services in scope:** LinqToMongoDB NuGet library

**Context:** `LinqToMongoDB` is a stateless, in-process translation library. It performs **no network I/O itself** — all I/O is delegated to `IMongoCollection<T>` instances provided by the consuming application. The library cannot own retry policies, circuit breakers, or connection pools because it has no visibility into connection lifecycle or transport health.

This spec covers two distinct concerns:

1. **Library-internal resilience** — in-process safety guards that prevent the library itself from causing resource exhaustion, stack overflow, or unbounded CPU consumption in the consumer's process.
2. **Consumer-side resilience guidance** — recommended patterns for consumers building MongoDB-backed applications on top of `LinqToMongoDB`. These are not enforced by the library but are documented here as normative guidance.

**Goals:**
- Define the internal safety guards (`TranslationTimeoutMs`, `MaxExpressionDepth`) and their default values, rationale, and tuning guidance.
- Define how the library propagates `CancellationToken` to the driver and what consumers should expect.
- Provide a complete consumer-side resilience recipe (retry, circuit breaker, timeout budget) using Polly v8 (.NET Resilience Extensions) for MongoDB driver calls made via this library.
- Ensure consumers understand which resilience concerns are their responsibility and which are handled by the library.

**Non-goals:**
- The library does not implement Polly pipelines, caching, connection pools, or rate limiters.
- This spec does not cover MongoDB server-side configuration (read/write concern, retryable reads/writes) — those are driver-level settings.
- This spec does not cover the consuming application's own resilience beyond the MongoDB dependency.

---

## 2. Dependency Inventory

The library has **one outbound dependency** at execution time: the `IMongoCollection<T>` instance provided by the consumer. The library calls the following driver methods:

| # | Dependency | Type | Criticality | Idempotent? | Notes |
|---|---|---|---|---|---|
| 1 | `IMongoCollection<T>.FindAsync` | MongoDB driver (NoSQL) | Critical | Yes — read-only | Used for `Where`/`OrderBy`/`Take`/`Skip` queries |
| 2 | `IMongoCollection<T>.AggregateAsync` | MongoDB driver (NoSQL) | Critical | Yes — read-only | Used for `GroupBy` and multi-stage queries |
| 3 | `IMongoCollection<T>.CountDocumentsAsync` | MongoDB driver (NoSQL) | Critical | Yes — read-only | Used for `CountAsync`, `LongCountAsync`, `AnyAsync` |
| 4 | `IMongoCollection<T>.DistinctAsync` | MongoDB driver (NoSQL) | Critical | Yes — read-only | Used for `Distinct` terminal |

All operations are **read-only**. No write operations are performed by this library in v1.

> The library does not own the `MongoClient`, connection pool, or session. Lifecycle management is entirely the consumer's responsibility.

---

## 3. Library-Internal Safety Guards

These are enforced by the library itself and are not configurable below their minimum safe values.

### 3.1 Translation Timeout (`TranslationTimeoutMs`)

| Property | Default | Minimum | Maximum | Configuration |
|---|---|---|---|---|
| `TranslationTimeoutMs` | 500 ms | 0 (disabled — not recommended) | No hard cap | `LinqToMongoDbOptions.TranslationTimeoutMs` |

**Mechanism:** A `CancellationTokenSource` with the configured timeout is created at the start of expression tree traversal. If traversal has not completed within `TranslationTimeoutMs`, the token is cancelled and `OperationCanceledException` is thrown. No driver call is made.

**When to tune:**
- **Decrease** (e.g. 100ms) in latency-sensitive services where a translation timeout should fail fast rather than burn request budget.
- **Increase** (e.g. 2000ms) in batch/offline services where queries are large and complex but latency is not critical.
- **Disable** (set to `0`) only in test harnesses or benchmarks — never in production.

**Observability:** When the translation timeout fires, the library emits a `linq_to_mongodb.translate` `Activity` span with status `Error` and tag `error.type=TranslationTimeout`. The `ILinqToMongoDbDiagnostics.OnQueryExecuted` callback is called with `OperationCanceledException`.

---

### 3.2 Maximum Expression Depth (`MaxExpressionDepth`)

| Property | Default | Minimum | Maximum | Configuration |
|---|---|---|---|---|
| `MaxExpressionDepth` | 64 | 1 | 512 | `LinqToMongoDbOptions.MaxExpressionDepth` |

**Mechanism:** Before recursive traversal begins, the library measures the maximum nesting depth of the expression tree using a non-recursive depth counter. If depth exceeds `MaxExpressionDepth`, `LinqTranslationException` is thrown immediately — no traversal occurs.

**Rationale:** Each level of recursive expression traversal consumes stack space. Without this guard, a sufficiently nested expression (`((((((a && b) && c) && d) ...))))`) could cause a `StackOverflowException`, which terminates the process and cannot be caught.

**When to tune:**
- Increase only if legitimate business queries produce expressions deeper than 64 (rare — typical LINQ predicates are < 10 levels deep).
- Do not decrease below 16 — standard LINQ queries with 3–4 chained `Where` clauses and nested `&&` expressions commonly reach depth 10–15.

---

### 3.3 CancellationToken Propagation

All async terminal methods accept a `CancellationToken` and propagate it to the underlying driver call:

```
Consumer CancellationToken
    → MongoQueryableExtensions.ToListAsync(ct)
        → FindExecutor.ExecuteAsync(queryPlan, ct)
            → IMongoCollection<T>.FindAsync(filter, options, ct)
```

**Library contract:**
- The consumer's `CancellationToken` is **always** forwarded to the driver call — it is never swallowed or replaced.
- If the consumer cancels the token before the driver call completes, `OperationCanceledException` propagates to the caller unchanged.
- If `TranslationTimeoutMs` fires its internal token, the resulting `OperationCanceledException` is **not** wrapped — it propagates directly. Consumers can distinguish it by checking `exception.CancellationToken`.
- `CancellationToken.None` is valid and disables consumer-side cancellation (translation timeout still applies).

---

## 4. Consumer-Side Resilience Guidance

The library delegates all MongoDB I/O to the consumer's `IMongoCollection<T>`. Consumers are responsible for wrapping their MongoDB operations with appropriate resilience policies. The following patterns are strongly recommended.

### 4.1 Recommended Timeout Budget

| Operation | Recommended timeout | Rationale |
|---|---|---|
| Simple `Find` (filter + sort + pagination) | 3 000 ms | p99 MongoDB read on indexed fields is typically < 100ms; 3s provides headroom for replica set elections. |
| `Aggregate` (GroupBy, multi-stage) | 10 000 ms | Aggregation pipelines over large collections can be significantly slower. |
| `CountDocuments` | 3 000 ms | Equivalent to `Find` — same budget. |
| Translation phase (`TranslationTimeoutMs`) | 500 ms (library default) | CPU-bound; 500ms is generous for any realistic expression tree. |

**Total per-request budget (example for a web API handler):**
```
Request budget:  1 500 ms (p99 SLO)
  └─ Translation:   500 ms (library timeout)
  └─ DB execution:  800 ms (consumer timeout, set on CancellationTokenSource)
  └─ Overhead:      200 ms (framework, serialisation, middleware)
```

Set a `CancellationTokenSource` with your execution budget and pass its token to terminal methods:

```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(httpContext.RequestAborted);
cts.CancelAfter(TimeSpan.FromMilliseconds(800));

var results = await orders
    .AsLinqQueryable(options)
    .Where(o => o.CustomerId == id)
    .ToListAsync(cts.Token);
```

---

### 4.2 Retry Policy (Polly v8 / Microsoft.Extensions.Resilience)

Apply retry only to transient, read-only operations. All `LinqToMongoDB` v1 operations are read-only and idempotent — retry is safe.

**Transient MongoDB error conditions to retry:**
- `MongoConnectionException` — network partition, connection reset
- `MongoCommandException` where `IsTransient` returns `true` (error codes: 11600, 11602, 13435, 189, 91)
- `TimeoutException` from driver timeout
- `OperationCanceledException` only if caused by the driver timeout, not the consumer's `RequestAborted` token

**Do NOT retry:**
- `LinqTranslationException` / `NotSupportedLinqOperatorException` — these are deterministic failures; retrying will produce the same result.
- `OperationCanceledException` caused by `HttpContext.RequestAborted` — the client has gone away.
- `MongoCommandException` where `IsTransient` is `false` — indicates a query error (bad field name, invalid aggregation stage), not a transient fault.

**Recommended Polly v8 pipeline:**

```csharp
// Register in Program.cs / DI container
services.AddResiliencePipeline("mongodb", builder =>
{
    builder
        // Retry: up to 3 attempts, exponential backoff with full jitter
        .AddRetry(new RetryStrategyOptions
        {
            MaxRetryAttempts = 2,           // 1 initial + 2 retries = 3 total
            Delay = TimeSpan.FromMilliseconds(100),
            MaxDelay = TimeSpan.FromMilliseconds(2_000),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,               // Full jitter
            ShouldHandle = new PredicateBuilder()
                .Handle<MongoConnectionException>()
                .Handle<TimeoutException>()
                .Handle<MongoCommandException>(ex => ex.IsTransient)
        })
        // Circuit breaker: open after 50% failure rate over 10 calls
        .AddCircuitBreaker(new CircuitBreakerStrategyOptions
        {
            FailureRatio = 0.5,
            SamplingDuration = TimeSpan.FromSeconds(30),
            MinimumThroughput = 10,
            BreakDuration = TimeSpan.FromSeconds(30),
            ShouldHandle = new PredicateBuilder()
                .Handle<MongoConnectionException>()
                .Handle<MongoCommandException>(ex => ex.IsTransient)
        })
        // Timeout: overall pipeline timeout (wraps retry + CB)
        .AddTimeout(TimeSpan.FromMilliseconds(10_000));
});
```

**Usage with LinqToMongoDB:**

```csharp
// Inject ResiliencePipelineProvider<string>
var pipeline = pipelineProvider.GetPipeline("mongodb");

var results = await pipeline.ExecuteAsync(
    async ct => await orders
        .AsLinqQueryable(options)
        .Where(o => o.Status == "pending")
        .ToListAsync(ct),
    cancellationToken);
```

---

### 4.3 Circuit Breaker

| Setting | Recommended value | Notes |
|---|---|---|
| Failure ratio to open | 50% | Over a 30-second sampling window |
| Minimum throughput | 10 calls | Prevents tripping on a single spike |
| Break duration | 30 seconds | Half-open probe after 30s |
| Half-open probes | 1 | One probe; success → closed, failure → open again |
| Fallback when open | Return empty / cached / degraded response | Depends on consumer's criticality classification |

**Fallback options when circuit is open:**

| Query type | Suggested fallback |
|---|---|
| List queries (feed, search) | Return empty list + `Retry-After` header to client |
| Count / Any | Return `0` / `false` with a `degraded` flag in response |
| Single-item fetch | Return `null` / 404 — do not serve stale without explicit cache |
| Aggregation / reporting | Return cached last-known result if available; else 503 |

**Observability:** Polly v8 emits `resilience.*` metrics automatically when `AddResilienceTelemetry()` is configured. Key metrics:

| Metric | Description |
|---|---|
| `resilience.polly.retry.attempts` | Retry count per operation |
| `resilience.polly.circuit_breaker.open` | Circuit breaker open events |
| `resilience.polly.timeout.timeouts` | Timeout fires per operation |

---

## 5. Caching

`LinqToMongoDB` contains no caching layer. Consumers who wish to cache query results should do so **outside** the library, at the application layer.

### Recommended cache-aside pattern

```csharp
// Application service — cache sits outside LinqToMongoDB
public async Task<List<Order>> GetPendingOrdersAsync(
    string customerId, CancellationToken ct)
{
    string cacheKey = $"orders:pending:{customerId}";

    if (_cache.TryGetValue(cacheKey, out List<Order>? cached))
        return cached!;

    var results = await _pipeline.ExecuteAsync(
        async token => await _orders
            .AsLinqQueryable()
            .Where(o => o.CustomerId == customerId && o.Status == "pending")
            .OrderByDescending(o => o.CreatedAt)
            .Take(50)
            .ToListAsync(token),
        ct);

    _cache.Set(cacheKey, results, TimeSpan.FromSeconds(60));
    return results;
}
```

### Caching rules (if consumers add a cache)

| Rule | Detail |
|---|---|
| Cache key namespace | `<service>:<entity>:<id>` — e.g. `orders:pending:cust-uuid` |
| TTL | Mandatory on every entry. Never set `TimeSpan.Zero` or no expiry. |
| Invalidation | Invalidate on confirmed write to the same entity. Never serve stale after a confirmed write. |
| PII in cache | If query results contain PII, encrypt cache entries at rest. Never store raw PII in shared Redis without per-field encryption. |
| Cache stampede | Use `IMemoryCache` with `GetOrCreateAsync` (lock on miss) or Polly `CacheStrategy` for distributed caches. |
| Cache failure | Cache miss/error must fall through to MongoDB — never propagate cache errors to the caller. |

---

## 6. Bulkhead Isolation

The library itself creates no thread pools or semaphores. Bulkhead isolation for MongoDB connections is the responsibility of the MongoDB.Driver connection pool and the consumer's Polly pipeline.

**Recommended Polly bulkhead (for high-concurrency services):**

```csharp
builder.AddConcurrencyLimiter(new ConcurrencyLimiterOptions
{
    PermitLimit = 50,       // Max concurrent MongoDB queries via LinqToMongoDB
    QueueLimit = 0          // Fail fast — no queue; return 503 immediately on saturation
});
```

Apply a tighter bulkhead to expensive aggregation queries than to simple Find queries:

| Query type | Recommended concurrency limit | Rationale |
|---|---|---|
| `Find` (simple filter/sort/page) | 100 concurrent | Low server CPU per query |
| `Aggregate` (GroupBy, multi-stage) | 20 concurrent | High server CPU; protect MongoDB from overload |
| `CountDocuments` | 50 concurrent | Medium CPU |

---

## 7. Rate Limiting

`LinqToMongoDB` imposes no rate limits. Consumer applications should implement rate limiting at the HTTP layer (before queries reach the MongoDB collection), not inside the query execution path.

If a MongoDB collection is accessed by multiple services, coordinate rate limits at the MongoDB Atlas / server level using connection pool sizing (`maxPoolSize` in the MongoDB.Driver connection string).

---

## 8. Observability

### Library-emitted signals

| Signal | Type | When emitted | Key attributes |
|---|---|---|---|
| `linq_to_mongodb.translate` Activity span | OTel Span | Every query | `linq.execution_strategy`, `linq.expression_depth`, `linq.operator_count` |
| `linq_to_mongodb.execute` Activity span | OTel Span | Every query (child of translate) | `db.system=mongodb`, `db.operation`, `db.mongodb.collection` |
| Translation timeout | `OperationCanceledException` + span `Status=Error` | When `TranslationTimeoutMs` fires | `error.type=TranslationTimeout` |
| Depth guard rejection | `LinqTranslationException` + span `Status=Error` | When `MaxExpressionDepth` exceeded | `error.type=ExpressionDepthExceeded` |

### Consumer-side metrics to track

| Metric | Source | Alert condition |
|---|---|---|
| `resilience.polly.retry.attempts` | Polly v8 telemetry | Rate > 10/min → investigate MongoDB health |
| `resilience.polly.circuit_breaker.open` | Polly v8 telemetry | Any open event → P1 alert, check MongoDB cluster |
| `resilience.polly.timeout.timeouts` | Polly v8 telemetry | Rate > 5/min → investigate slow queries |
| `linq_to_mongodb.translate` span duration | OTel → your APM | p99 > 50ms → investigate expression complexity |

---

## 9. ADR Checklist

No new ADRs are required for this spec — all resilience decisions are either internal library constraints (covered by ADRs 0001–0006) or consumer-side recommendations with no single correct choice.

Consumers who adopt the Polly v8 patterns above and have not previously standardised on Polly should write a service-level ADR documenting:
- [ ] Resilience library choice (Polly v8 / custom)
- [ ] MongoDB circuit breaker thresholds (if deviating from the recommended values above)
- [ ] Cache technology choice (if adding a cache layer on top of LinqToMongoDB)

---

## 10. Links

- Service spec: [docs/architecture/service-linq-to-mongodb.md](docs/architecture/service-linq-to-mongodb.md)
- API spec: [docs/api/linq-to-mongodb-api.md](docs/api/linq-to-mongodb-api.md)
- ADRs: [docs/adr/](docs/adr/)
- System spec: [docs/architecture/system-linq-to-mongodb.md](docs/architecture/system-linq-to-mongodb.md)
