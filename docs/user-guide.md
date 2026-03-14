# LinqToMongoDB — User Guide

## Overview

LinqToMongoDB translates .NET LINQ expression trees into the optimal MongoDB driver call at runtime, eliminating the need for hand-authored `FilterDefinition<T>`, `PipelineDefinition<T,TResult>`, and `BsonDocument` aggregation pipelines. Write standard C# LINQ queries against your `IMongoCollection<T>` and let LinqToMongoDB select and execute the best driver path — `Find`, `Aggregate`, or scalar — automatically.

## Requirements

- **.NET runtime:** `netstandard2.1` or `net8.0`
- **MongoDB.Driver:** ≥ 2.19.0
- **MongoDB server:** Any version supported by MongoDB.Driver 2.19.x
- **Language version:** C# 8+ (for nullable reference types)

## Installation

```bash
dotnet add package LinqToMongoDB
```

Or via the NuGet Package Manager:

```
Install-Package LinqToMongoDB
```

No service registration or DI configuration is required. The library is purely extension-method–based.

## Quick Start

```csharp
using LinqToMongoDB;

// 1. Get your collection from the MongoDB driver as usual
IMongoCollection<Order> orders = database.GetCollection<Order>("orders");

// 2. Call AsLinqQueryable() to attach the translation engine
// 3. Build your LINQ query
// 4. Await a terminal method — translation and execution happen here
List<Order> pendingOrders = await orders
    .AsLinqQueryable()
    .Where(o => o.Status == "pending" && o.Total > 100m)
    .OrderByDescending(o => o.CreatedAt)
    .Take(20)
    .ToListAsync(cancellationToken);
```

No query is executed until `ToListAsync` (or any other terminal method) is called.

## Usage

### Filtering

```csharp
// Single predicate
var highValue = await orders
    .AsLinqQueryable()
    .Where(o => o.Total > 500m)
    .ToListAsync(ct);

// Compound predicates (&&, ||, !)
var urgent = await orders
    .AsLinqQueryable()
    .Where(o => o.Status == "pending" && (o.Total > 1000m || o.Priority == "high"))
    .ToListAsync(ct);

// String methods
var matching = await products
    .AsLinqQueryable()
    .Where(p => p.Name.StartsWith("Widget") || p.Description.Contains("sale"))
    .ToListAsync(ct);

// $in via collection.Contains
var statusFilter = new[] { "pending", "processing" };
var inProgress = await orders
    .AsLinqQueryable()
    .Where(o => statusFilter.Contains(o.Status))
    .ToListAsync(ct);

// Nested property access (dot-notation)
var cityOrders = await orders
    .AsLinqQueryable()
    .Where(o => o.ShippingAddress.City == "London")
    .ToListAsync(ct);
```

### Projection

```csharp
// Select a subset of fields (maps to $project)
var summaries = await orders
    .AsLinqQueryable()
    .Where(o => o.Total > 500m)
    .Select(o => new OrderSummary { Id = o.Id, Total = o.Total, Status = o.Status })
    .ToListAsync(ct);
```

### Sorting

```csharp
// Single key
var newest = await orders
    .AsLinqQueryable()
    .OrderByDescending(o => o.CreatedAt)
    .ToListAsync(ct);

// Compound sort
var sorted = await orders
    .AsLinqQueryable()
    .OrderBy(o => o.Status)
    .ThenByDescending(o => o.Total)
    .ToListAsync(ct);
```

### Pagination

```csharp
// Skip + Take (always translated as $skip before $limit)
int page = 2, pageSize = 25;
var page2 = await orders
    .AsLinqQueryable()
    .Where(o => o.Status == "pending")
    .OrderByDescending(o => o.CreatedAt)
    .Skip(page * pageSize)
    .Take(pageSize)
    .ToListAsync(ct);
```

### Grouping and Aggregation

GroupBy triggers the `Aggregate` execution strategy (`$group` pipeline).

```csharp
// Count and sum per group
var stats = await orders
    .AsLinqQueryable()
    .Where(o => o.CreatedAt >= DateTime.UtcNow.AddDays(-30))
    .GroupBy(o => o.Status)
    .Select(g => new
    {
        Status   = g.Key,
        Count    = g.Count(),
        Total    = g.Sum(o => o.Total),
        MaxOrder = g.Max(o => o.Total),
        AvgOrder = g.Average(o => o.Total)
    })
    .ToListAsync(ct);
```

> **v1 constraint:** `GroupBy` supports a single key only. Compound group keys throw `NotSupportedLinqOperatorException`.

### Scalar Terminals

```csharp
// Count
long pending = await orders.AsLinqQueryable()
    .Where(o => o.Status == "pending")
    .CountAsync(ct);

// Any
bool hasOverdue = await orders.AsLinqQueryable()
    .Where(o => o.DueDate < DateTime.UtcNow && o.Status != "completed")
    .AnyAsync(ct);

// First/FirstOrDefault
Order? latest = await orders.AsLinqQueryable()
    .Where(o => o.CustomerId == customerId)
    .OrderByDescending(o => o.CreatedAt)
    .FirstOrDefaultAsync(ct);

// Single/SingleOrDefault (adds implicit Limit(2) — throws if > 1 result)
Order? byRef = await orders.AsLinqQueryable()
    .Where(o => o.ReferenceNumber == "REF-001")
    .SingleOrDefaultAsync(ct);
```

### Streaming with ForEachAsync / AsAsyncEnumerable

```csharp
// Callback-based streaming
await orders.AsLinqQueryable()
    .Where(o => o.Status == "pending")
    .ForEachAsync(async o => await ProcessOrderAsync(o), ct);

// await foreach
await foreach (var order in orders.AsLinqQueryable()
    .Where(o => o.Status == "pending")
    .AsAsyncEnumerable(ct))
{
    await ProcessOrderAsync(order);
}
```

### Static Escape Hatch — MongoTranslator

Use `MongoTranslator` when you need a translated driver type without executing a query, or to compose LinqToMongoDB output with hand-authored pipeline stages.

```csharp
// Translate a predicate to FilterDefinition<T>
FilterDefinition<Order> filter = MongoTranslator.Filter<Order>(
    o => o.Status == "pending" && o.Total > 100m);

// Compose with a $lookup stage LinqToMongoDB does not yet support
var pipeline = new EmptyPipelineDefinition<Order>()
    .Match(filter)
    .Lookup<Order, Customer, OrderWithCustomer>(
        database.GetCollection<Customer>("customers"),
        o => o.CustomerId, c => c.Id, owc => owc.Customer);

// Inspect the query plan for testing/debugging
QueryPlan<Order> plan = MongoTranslator.Explain<Order>(
    orders.AsLinqQueryable().Where(o => o.Status == "pending"),
    new LinqToMongoDbOptions { IncludeValuesInDiagnostics = true });

Console.WriteLine(plan.Strategy);          // Find | Aggregate | Scalar
Console.WriteLine(plan.TranslatedQuery);   // BsonDocument representation
```

### Diagnostics Sink

Implement `ILinqToMongoDbDiagnostics` to receive query plan information after each translation+execution cycle.

```csharp
public class QueryLogger : ILinqToMongoDbDiagnostics
{
    private readonly ILogger _logger;
    public QueryLogger(ILogger logger) => _logger = logger;

    public void OnQueryTranslated(DiagnosticsPayload payload)
    {
        _logger.LogDebug("Translated in {Ms:F2}ms via {Strategy}",
            TimeSpan.FromTicks(payload.TranslationElapsedTicks).TotalMilliseconds,
            payload.Strategy);
    }

    public void OnQueryExecuted(DiagnosticsPayload payload, Exception? ex)
    {
        if (ex is not null)
            _logger.LogError(ex, "Execution failed after {Ms:F2}ms",
                TimeSpan.FromTicks(payload.ExecutionElapsedTicks).TotalMilliseconds);
    }
}

// Wire up via options
var options = new LinqToMongoDbOptions { DiagnosticsSink = new QueryLogger(logger) };
var queryable = orders.AsLinqQueryable(options);
```

### OpenTelemetry Tracing

LinqToMongoDB emits `System.Diagnostics.Activity` spans automatically. No direct OTel SDK dependency is required in the library — configure it in your host application:

```csharp
// In your ASP.NET Core / host startup
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing
        .AddSource("LinqToMongoDB")   // pick up library spans
        .AddOtlpExporter());
```

Each query emits two spans:
- `linq_to_mongodb.translate` — expression tree traversal and IR construction
- `linq_to_mongodb.execute` — MongoDB driver call

## Configuration

All configuration is via `LinqToMongoDbOptions` (immutable record):

```csharp
var options = new LinqToMongoDbOptions
{
    TranslationTimeoutMs      = 500,    // abort translation after 500 ms (default)
    MaxExpressionDepth        = 64,     // reject expression trees deeper than 64 levels (default)
    IncludeValuesInDiagnostics = false, // never expose predicate literals in diagnostics (default)
    DiagnosticsSink           = null    // no diagnostics sink (default)
};

var queryable = collection.AsLinqQueryable(options);

// Share a single options instance across all queries (it is thread-safe)
public static readonly LinqToMongoDbOptions ProductionOptions = new()
{
    DiagnosticsSink = new QueryLogger(logger)
};
```

| Option | Type | Default | Description |
|---|---|---|---|
| `TranslationTimeoutMs` | `int` | `500` | Max milliseconds for expression tree translation. Set to `0` to disable (not recommended in production). |
| `MaxExpressionDepth` | `int` | `64` | Max nesting depth of the expression tree. Expressions deeper than this are rejected before traversal. |
| `IncludeValuesInDiagnostics` | `bool` | `false` | When `true`, predicate literal values are included in `DiagnosticsPayload`, `Activity` attributes, and `QueryPlan.TranslatedQuery`. Do not enable in production without a data classification review. |
| `DiagnosticsSink` | `ILinqToMongoDbDiagnostics?` | `null` | Receives query plan data after each translate+execute cycle. Must be thread-safe. |

## Supported LINQ Operators (v1)

| Category | Operators |
|---|---|
| Filtering | `Where` (supports `&&`, `\|\|`, `!`, comparisons, `string.Contains/StartsWith/EndsWith`, `string.IsNullOrEmpty`, `collection.Contains`) |
| Projection | `Select` (field selection and simple computed fields) |
| Sorting | `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending` |
| Pagination | `Take`, `Skip` |
| Grouping | `GroupBy` (single key) + `Select` with `Count`, `Sum`, `Min`, `Max`, `Average` |
| Scalars | `CountAsync`, `LongCountAsync`, `AnyAsync`, `FirstAsync`, `FirstOrDefaultAsync`, `SingleAsync`, `SingleOrDefaultAsync` |
| Set | `Distinct`, `collection.Contains` (→ `$in`) |

**Not supported in v1** (throws `NotSupportedLinqOperatorException`):
`Join`, `GroupJoin`, `SelectMany`, `Aggregate` (with seed), `Zip`, `ToLookup`, `Except`, `Intersect`, `Union`, top-level `Sum`/`Min`/`Max`/`Average` without `GroupBy`.

## Troubleshooting

### `NotSupportedLinqOperatorException` — operator not in v1 scope

**Cause:** A LINQ operator outside the v1 set was used (e.g. `Join`, `SelectMany`).

**Fix:** Use `MongoTranslator.Filter()` to translate the supported portion and compose the unsupported stage manually with the MongoDB driver.

---

### `LinqTranslationException` — expression node cannot be translated

**Cause:** A predicate or projection contains an unsupported C# construct (e.g. `x.Name.ToLower() == "foo"`, a delegate invocation, or a ternary inside a filter).

**Fix:** Rewrite the predicate using supported constructs. For case-insensitive string matching, use a case-insensitive regex or configure a case-insensitive MongoDB collation on the collection.

---

### `InvalidOperationException`: synchronous execution not supported

**Cause:** A synchronous LINQ terminal was called (e.g. `.ToList()`, `.First()` without `Async`).

**Fix:** Use the async terminal methods: `ToListAsync`, `FirstAsync`, `FirstOrDefaultAsync`, etc.

---

### `OperationCanceledException` during translation (not execution)

**Cause:** The expression tree translation exceeded `TranslationTimeoutMs` (default: 500 ms). This typically indicates a pathologically complex or deeply nested LINQ query.

**Fix:** Simplify the query, or increase `TranslationTimeoutMs` in `LinqToMongoDbOptions`. Consider splitting a complex query into multiple smaller queries.

---

### Predicate values appearing in logs / spans

**Cause:** `IncludeValuesInDiagnostics` is set to `true`.

**Fix:** Set `IncludeValuesInDiagnostics = false` (the default) in production. Review your data classification policy before enabling it in any environment.

---

### Compound `GroupBy` throws `NotSupportedLinqOperatorException`

**Cause:** GroupBy with a multi-field anonymous key is not supported in v1.

**Fix:** Use a single-key `GroupBy`, or perform the aggregation with a hand-authored `PipelineDefinition` using the MongoDB driver directly.

## Contributing

Please open an issue or pull request on the repository. Before submitting a PR:

1. Run `dotnet format` — the build treats all formatting errors as errors.
2. Ensure all unit and integration tests pass: `dotnet test`.
3. Add tests for any new operator or behaviour.
4. Follow Conventional Commits for your commit messages.
