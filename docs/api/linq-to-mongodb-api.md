# LinqToMongoDB — Public C# API Surface Specification

**Version:** 1.0.0
**NuGet package:** `LinqToMongoDB`
**Target frameworks:** `netstandard2.1`, `net8.0`
**Date:** 2026-03-08
**Status:** Draft

> This document specifies the **public C# API contract** of the `LinqToMongoDB` NuGet package. It is not a REST API spec. The public surface defined here is the SemVer compatibility contract: any breaking change to a type, method signature, or behaviour documented here requires a major version bump.

---

## Namespace Layout

```
LinqToMongoDB
├── MongoQueryable<T>                    // IQueryable<T> + IQueryProvider implementation
├── MongoCollectionExtensions            // AsLinqQueryable() extension on IMongoCollection<T>
├── MongoQueryableExtensions             // ToListAsync, FirstOrDefaultAsync, etc.
├── MongoTranslator                      // Static translation escape hatch
├── LinqToMongoDbOptions                 // Configuration record
├── ILinqToMongoDbDiagnostics            // Opt-in diagnostics sink interface
├── DiagnosticsPayload                   // Diagnostics data record
├── ExecutionStrategy                    // Enum: Find | Aggregate | Scalar
├── LinqTranslationException             // Base translation error
└── NotSupportedLinqOperatorException    // Unsupported operator error (: LinqTranslationException)
```

All public types live in the root `LinqToMongoDB` namespace. No sub-namespaces are part of the public API in v1.

---

## 1. Entry Point — `MongoCollectionExtensions`

Extension methods on `IMongoCollection<T>` that provide the primary consumer entry point.

```csharp
namespace LinqToMongoDB;

public static class MongoCollectionExtensions
{
    /// <summary>
    /// Returns an IQueryable[T] backed by the LinqToMongoDB translation engine.
    /// Queries are not executed until a terminal async method is called (ToListAsync, etc.).
    /// </summary>
    /// <param name="collection">The MongoDB collection to query.</param>
    /// <param name="options">
    ///   Optional translation options. If null, LinqToMongoDbOptions.Default is used.
    /// </param>
    public static IQueryable<T> AsLinqQueryable<T>(
        this IMongoCollection<T> collection,
        LinqToMongoDbOptions? options = null);
}
```

**Usage:**
```csharp
IMongoCollection<Order> orders = database.GetCollection<Order>("orders");

List<Order> result = await orders
    .AsLinqQueryable()
    .Where(o => o.Status == "pending" && o.Total > 100m)
    .OrderByDescending(o => o.CreatedAt)
    .Take(20)
    .ToListAsync(cancellationToken);
```

**Deferred execution model:**
- `AsLinqQueryable()` is synchronous and allocates a `MongoQueryable<T>` — no I/O occurs.
- Each LINQ operator (`Where`, `OrderBy`, `Take`, etc.) returns a new `IQueryable<T>` wrapping the accumulated expression tree — no I/O occurs.
- Translation and execution occur **only** when a terminal async method is called (`ToListAsync`, `CountAsync`, etc.).
- No synchronous materialisation methods are provided. See ADR 0006.

---

## 2. `MongoQueryable<T>`

The internal `IQueryable<T>` / `IQueryProvider` implementation. Consumers receive this as `IQueryable<T>` from `AsLinqQueryable()` — the concrete type is an implementation detail and **must not be used directly** in consumer code.

```csharp
// Internal — do not reference MongoQueryable<T> directly in consumer code.
// Use IQueryable<T> as the declared type.
internal sealed class MongoQueryable<T> : IQueryable<T>, IQueryProvider, IOrderedQueryable<T>
```

**Why `IOrderedQueryable<T>`:** The standard `Queryable.OrderBy` and `Queryable.ThenBy` extension methods cast the result of `IQueryProvider.CreateQuery<T>()` to `IOrderedQueryable<T>` internally before returning it. `MongoQueryable<T>` implements this interface so that sort chaining works without a runtime `InvalidCastException`. Consumers always receive `IQueryable<T>` — the cast is transparent.

**`IQueryProvider` contract:**
- `CreateQuery<TElement>(Expression expression)` — called by LINQ operator methods; wraps the new expression in a fresh `MongoQueryable<TElement>`. Never executes I/O.
- `Execute<TResult>(Expression expression)` — called by LINQ synchronous terminals (`First()`, `Single()`, etc.); throws `InvalidOperationException` with message: `"LinqToMongoDB does not support synchronous execution. Use ToListAsync, FirstOrDefaultAsync, or CountAsync instead."` This is by design (ADR 0006).

---

## 3. Terminal Methods — `MongoQueryableExtensions`

All materialisation methods. Every method accepts a `CancellationToken` as a non-optional parameter.

```csharp
namespace LinqToMongoDB;

public static class MongoQueryableExtensions
{
    /// <summary>Materialises all results into a List[T].</summary>
    /// <exception cref="LinqTranslationException">If expression tree cannot be translated.</exception>
    /// <exception cref="NotSupportedLinqOperatorException">If an unsupported operator is used.</exception>
    public static Task<List<T>> ToListAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>
    ///   Returns the first element matching the query, or default(T) if no results.
    ///   Applies an implicit Limit(1) at the driver level.
    /// </summary>
    public static Task<T?> FirstOrDefaultAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>Returns the first element. Throws InvalidOperationException if no results.</summary>
    public static Task<T> FirstAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>
    ///   Returns the only element, or default(T) if no results.
    ///   Applies an implicit Limit(2) — throws InvalidOperationException if more than one result.
    /// </summary>
    public static Task<T?> SingleOrDefaultAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>Returns the only element. Throws if zero or more than one result.</summary>
    public static Task<T> SingleAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>Returns the count of matching documents as long.</summary>
    public static Task<long> CountAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>Returns the count of matching documents as long (alias of CountAsync).</summary>
    public static Task<long> LongCountAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>Returns true if any document matches the query; false otherwise.</summary>
    public static Task<bool> AnyAsync<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken);

    /// <summary>
    ///   Streams results via an async cursor. The action is invoked for each document.
    ///   Respects CancellationToken on each iteration.
    /// </summary>
    public static Task ForEachAsync<T>(
        this IQueryable<T> source,
        Func<T, Task> action,
        CancellationToken cancellationToken);

    /// <summary>Synchronous action overload for ForEachAsync.</summary>
    public static Task ForEachAsync<T>(
        this IQueryable<T> source,
        Action<T> action,
        CancellationToken cancellationToken);

    /// <summary>
    ///   Returns an IAsyncEnumerable[T] for use with await foreach.
    ///   Execution begins on first MoveNextAsync call.
    /// </summary>
    public static IAsyncEnumerable<T> AsAsyncEnumerable<T>(
        this IQueryable<T> source,
        CancellationToken cancellationToken = default);
}
```

**`CancellationToken` contract:**
- All async terminals require an explicit `CancellationToken`. Pass `CancellationToken.None` if no cancellation is needed.
- Cancellation is propagated to the underlying `IMongoCollection<T>` driver call.
- If the translation phase exceeds `LinqToMongoDbOptions.TranslationTimeoutMs`, the token is cancelled internally and `OperationCanceledException` is thrown before any driver call is made.

---

## 4. Static Escape Hatch — `MongoTranslator`

For consumers who need translated driver definitions **without executing** a query (e.g. to compose with hand-authored pipeline stages, or to inspect the translated query for logging).

```csharp
namespace LinqToMongoDB;

public static class MongoTranslator
{
    /// <summary>
    ///   Translates a predicate expression to a FilterDefinition[T].
    ///   Synchronous — pure in-process CPU work, no I/O.
    /// </summary>
    /// <param name="predicate">A LINQ predicate expression, e.g. x => x.Age > 18.</param>
    /// <param name="options">Optional translation options.</param>
    /// <returns>A FilterDefinition[T] ready to pass to IMongoCollection[T].Find(...).</returns>
    /// <exception cref="LinqTranslationException">If the expression cannot be translated.</exception>
    public static FilterDefinition<T> Filter<T>(
        Expression<Func<T, bool>> predicate,
        LinqToMongoDbOptions? options = null);

    /// <summary>
    ///   Translates an IQueryable[T] to a PipelineDefinition[T, TResult].
    ///   Synchronous — pure in-process CPU work, no I/O.
    ///   Use when you need to inspect or extend the pipeline before execution.
    /// </summary>
    public static PipelineDefinition<T, TResult> Pipeline<T, TResult>(
        IQueryable<TResult> queryable,
        LinqToMongoDbOptions? options = null);

    /// <summary>
    ///   Translates an IQueryable[T] and returns the full QueryPlan,
    ///   including the selected ExecutionStrategy and the translated BsonDocument representation.
    ///   Intended for diagnostics and testing only.
    /// </summary>
    public static QueryPlan<T> Explain<T>(
        IQueryable<T> queryable,
        LinqToMongoDbOptions? options = null);
}
```

**`QueryPlan<T>` (returned by `Explain`):**

```csharp
public sealed record QueryPlan<T>
{
    /// <summary>The selected execution strategy.</summary>
    public ExecutionStrategy Strategy { get; init; }

    /// <summary>
    ///   The translated query as a BsonDocument.
    ///   For Find: the filter document. For Aggregate: the full pipeline array.
    ///   Only populated if LinqToMongoDbOptions.IncludeValuesInDiagnostics is true;
    ///   otherwise returns BsonDocument.Empty.
    /// </summary>
    public BsonDocument TranslatedQuery { get; init; }

    /// <summary>Translation duration in ticks (Stopwatch.GetTimestamp units).</summary>
    public long TranslationElapsedTicks { get; init; }
}
```

---

## 5. Configuration — `LinqToMongoDbOptions`

```csharp
namespace LinqToMongoDB;

public sealed record LinqToMongoDbOptions
{
    /// <summary>
    ///   Maximum time allowed for expression tree translation before cancellation.
    ///   Default: 500 ms. Set to 0 to disable the timeout (not recommended for production).
    /// </summary>
    public int TranslationTimeoutMs { get; init; } = 500;

    /// <summary>
    ///   Maximum nesting depth of the LINQ expression tree accepted for translation.
    ///   Expressions deeper than this value are rejected before traversal begins.
    ///   Default: 64.
    /// </summary>
    public int MaxExpressionDepth { get; init; } = 64;

    /// <summary>
    ///   When true, literal predicate values (e.g. the "18" in x.Age > 18) are included
    ///   in diagnostics output, Activity span attributes, and QueryPlan.TranslatedQuery.
    ///   Default: false. Never enable in production without a data classification review.
    /// </summary>
    public bool IncludeValuesInDiagnostics { get; init; } = false;

    /// <summary>
    ///   Optional diagnostics sink. Called synchronously after each translation+execution cycle.
    ///   Default: null (no-op).
    /// </summary>
    public ILinqToMongoDbDiagnostics? DiagnosticsSink { get; init; } = null;

    /// <summary>Singleton with all defaults applied.</summary>
    public static LinqToMongoDbOptions Default { get; } = new();
}
```

---

## 6. Diagnostics — `ILinqToMongoDbDiagnostics` and `DiagnosticsPayload`

```csharp
namespace LinqToMongoDB;

/// <summary>
///   Opt-in diagnostics sink. Implement and register via LinqToMongoDbOptions.DiagnosticsSink
///   to receive query plan information after each translation+execution cycle.
///   Implementations must be thread-safe — this interface may be called concurrently.
/// </summary>
public interface ILinqToMongoDbDiagnostics
{
    /// <summary>
    ///   Called after translation completes and before execution begins.
    ///   Not called if translation throws.
    /// </summary>
    void OnQueryTranslated(DiagnosticsPayload payload);

    /// <summary>
    ///   Called after execution completes (success or failure).
    ///   executionException is null on success.
    /// </summary>
    void OnQueryExecuted(DiagnosticsPayload payload, Exception? executionException);
}

public sealed record DiagnosticsPayload
{
    /// <summary>String representation of the original LINQ expression tree.</summary>
    public string ExpressionSummary { get; init; }

    /// <summary>
    ///   The translated query as BsonDocument (filter or pipeline).
    ///   BsonDocument.Empty if IncludeValuesInDiagnostics is false.
    /// </summary>
    public BsonDocument TranslatedQuery { get; init; }

    /// <summary>The execution strategy selected by QueryPlanner.</summary>
    public ExecutionStrategy Strategy { get; init; }

    /// <summary>Time spent in expression tree translation (Stopwatch ticks).</summary>
    public long TranslationElapsedTicks { get; init; }

    /// <summary>Time spent in MongoDB driver execution (Stopwatch ticks). Zero if not yet executed.</summary>
    public long ExecutionElapsedTicks { get; init; }

    /// <summary>UTC timestamp when translation began.</summary>
    public DateTimeOffset Timestamp { get; init; }
}
```

---

## 7. `ExecutionStrategy` Enum

```csharp
namespace LinqToMongoDB;

/// <summary>The MongoDB driver execution path selected by the QueryPlanner.</summary>
public enum ExecutionStrategy
{
    /// <summary>
    ///   IMongoCollection[T].FindAsync — used when the query contains only
    ///   filter, projection, sort, and/or pagination (no GroupBy or multi-stage aggregation).
    /// </summary>
    Find,

    /// <summary>
    ///   IMongoCollection[T].AggregateAsync — used when the query contains
    ///   GroupBy, multi-stage projections, or other aggregation pipeline stages.
    /// </summary>
    Aggregate,

    /// <summary>
    ///   Scalar driver calls: CountDocumentsAsync, Find().Limit(1), DistinctAsync.
    ///   Used for Count, LongCount, Any, First, FirstOrDefault, Single, SingleOrDefault, Distinct terminals.
    /// </summary>
    Scalar
}
```

---

## 8. Exception Types

```csharp
namespace LinqToMongoDB;

/// <summary>
///   Base exception for all LinqToMongoDB translation errors.
///   Thrown when an expression tree node cannot be translated to a MongoDB query construct.
///
///   The Message property never includes predicate literal values unless
///   IncludeValuesInDiagnostics is true. By default it includes only type and operator names.
/// </summary>
public class LinqTranslationException : Exception
{
    /// <summary>The .NET expression node type that could not be translated.</summary>
    public string ExpressionNodeType { get; }

    public LinqTranslationException(string expressionNodeType, string message)
        : base(message) { ExpressionNodeType = expressionNodeType; }

    public LinqTranslationException(string expressionNodeType, string message, Exception inner)
        : base(message, inner) { ExpressionNodeType = expressionNodeType; }
}

/// <summary>
///   Thrown when a LINQ operator is syntactically valid but outside the supported v1 operator set.
///   See ADR 0003 for the full v1 scope and deferral plan.
///
///   Example message:
///   "LINQ operator 'Join' is not supported in LinqToMongoDB v1. Support is planned for v2.
///    Use MongoTranslator.Filter() and compose the $lookup stage manually as a workaround."
/// </summary>
public sealed class NotSupportedLinqOperatorException : LinqTranslationException
{
    /// <summary>The name of the unsupported LINQ operator (e.g. "Join", "SelectMany").</summary>
    public string OperatorName { get; }

    /// <summary>The library version in which this operator is planned (e.g. "v2").</summary>
    public string PlannedVersion { get; }

    public NotSupportedLinqOperatorException(string operatorName, string plannedVersion)
        : base(operatorName, BuildMessage(operatorName, plannedVersion))
    {
        OperatorName = operatorName;
        PlannedVersion = plannedVersion;
    }

    private static string BuildMessage(string op, string version) =>
        $"LINQ operator '{op}' is not supported in LinqToMongoDB v1. " +
        $"Support is planned for {version}. " +
        $"Use MongoTranslator.Filter() and compose the required stage manually as a workaround.";
}
```

---

## 9. Supported LINQ Operators (v1)

The following operators are fully supported. Any operator not listed throws `NotSupportedLinqOperatorException`.

### Filtering
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `Where(predicate)` | `$match` / Find filter | Supports `&&`, `\|\|`, `!`, comparison operators, `string.Contains`, `string.StartsWith`, `string.EndsWith`, `.Contains()` on collection (→ `$in`) |

### Projection
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `Select(selector)` | `$project` | Field selection and simple computed fields. Complex expressions (method calls, arithmetic) mapped where possible; unsupported selectors throw `LinqTranslationException`. |

### Sorting
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `OrderBy(keySelector)` | `$sort` ascending | |
| `OrderByDescending(keySelector)` | `$sort` descending | |
| `ThenBy(keySelector)` | Compound `$sort` ascending | Must follow `OrderBy` / `OrderByDescending` |
| `ThenByDescending(keySelector)` | Compound `$sort` descending | Must follow `OrderBy` / `OrderByDescending` |

### Pagination
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `Take(count)` | `$limit` / Find `.Limit()` | |
| `Skip(count)` | `$skip` / Find `.Skip()` | `$skip` always applied before `$limit` by rewrite rules |

### Grouping (triggers `Aggregate` strategy)
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `GroupBy(keySelector)` | `$group` | Single key only in v1. Compound keys → `NotSupportedLinqOperatorException`. |
| `GroupBy(...).Select(g => new { Key = g.Key, Count = g.Count() })` | `$group` with `$sum:1` | |
| `GroupBy(...).Select(g => new { ..., Sum = g.Sum(x => x.Field) })` | `$group` with `$sum` | |
| `GroupBy(...).Select(g => new { ..., Min = g.Min(x => x.Field) })` | `$group` with `$min` | |
| `GroupBy(...).Select(g => new { ..., Max = g.Max(x => x.Field) })` | `$group` with `$max` | |
| `GroupBy(...).Select(g => new { ..., Avg = g.Average(x => x.Field) })` | `$group` with `$avg` | |

### Scalar terminals (triggers `Scalar` strategy)
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `CountAsync` / `LongCountAsync` | `CountDocumentsAsync` | Filter predicate from `Where` is applied |
| `AnyAsync` | `CountDocumentsAsync(...).Limit(1)` result > 0 | |
| `FirstAsync` / `FirstOrDefaultAsync` | `Find(...).Limit(1)` | `FirstAsync` throws `InvalidOperationException` if empty |
| `SingleAsync` / `SingleOrDefaultAsync` | `Find(...).Limit(2)` | Throws if > 1 result |

### Set / membership
| LINQ operator | MongoDB mapping | Notes |
|---|---|---|
| `Distinct()` | `DistinctAsync` or `$group` by all fields | Requires `Select` before `Distinct` for field-level distinct; document-level distinct uses `$group` |
| `collection.Contains(x.Field)` | `$in` | Where `collection` is an in-memory `IEnumerable<T>` constant |

### Not supported in v1 (throws `NotSupportedLinqOperatorException`)
`Join`, `GroupJoin`, `SelectMany`, `Aggregate` (with seed), `Zip`, `ToLookup`, `Except`, `Intersect`, `Union`, `Sum`/`Min`/`Max`/`Average` as top-level terminals (without `GroupBy`).

---

## 10. Predicate Expression Support

Within `Where` and `Select`, the following C# expression constructs are supported:

### Supported binary operators
`==`, `!=`, `<`, `<=`, `>`, `>=`, `&&`, `||`, `!`

### Supported member access
- Direct property / field access: `x.Name`, `x.Address.City` (nested dot-notation)
- Nullable value access: `x.NullableInt.Value`, `x.NullableInt.HasValue`

### Supported method calls
| C# method | MongoDB mapping |
|---|---|
| `string.Contains(value)` | `{ field: { $regex: /value/ } }` |
| `string.StartsWith(value)` | `{ field: { $regex: /^value/ } }` |
| `string.EndsWith(value)` | `{ field: { $regex: /value$/ } }` |
| `string.IsNullOrEmpty(x.Field)` | `{ $or: [ { field: null }, { field: "" } ] }` |
| `Enumerable.Contains(collection, x.Field)` / `collection.Contains(x.Field)` | `{ field: { $in: [...] } }` |
| `Array.Contains` / `List.Contains` | `{ field: { $in: [...] } }` |

### Implicit numeric type widening

The C# compiler inserts `Convert` nodes in expression trees when an integer literal is compared to a wider numeric type (e.g. `o.Amount > 50` where `Amount` is `decimal` — the literal `50` becomes `Convert(Constant(50, Int32), Decimal)`). The expression visitor handles these `UnaryExpression(Convert)` nodes by compiling and evaluating the subexpression to produce the correctly typed constant. Consumers do **not** need to suffix literals (e.g. `50m`) for comparisons involving `decimal`, `long`, `double`, or `float` fields — the widening is transparent.

### Not supported in predicates (throws `LinqTranslationException`)
- Arbitrary method calls (e.g. `x.Name.ToLower() == "foo"` — use case-insensitive regex instead)
- Static method calls other than those listed above
- Delegate invocations within the expression tree
- `switch` expressions, conditional (`?:`) ternaries within filter predicates

---

## 11. Versioning Policy

This library follows [Semantic Versioning 2.0.0](https://semver.org/).

The **public API surface** (every type, method, and property in sections 1–10 of this document) is the compatibility contract.

### Breaking changes (require major version bump)
- Removing or renaming a public type, method, property, or enum value
- Changing a method parameter type or return type
- Adding a required parameter to an existing method
- Changing exception types thrown for existing error conditions
- Narrowing the supported operator set
- Reducing `netstandard2.1` or `net8.0` TFM support

### Non-breaking changes (minor version bump)
- Adding new extension methods to `MongoQueryableExtensions`
- Adding new optional parameters (with defaults) to existing methods
- Adding new types to the public namespace
- Expanding the supported operator set (new operators)
- Adding new properties to `DiagnosticsPayload` or `LinqToMongoDbOptions`
- Adding new `ExecutionStrategy` enum values

### Patch version
- Bug fixes that do not change observable API behaviour
- Performance improvements
- Documentation corrections

### Pre-release
- Alpha (`1.0.0-alpha.N`): API shape may change. Not for production.
- Beta (`1.0.0-beta.N`): API shape is stable. Integration testing phase.
- RC (`1.0.0-rc.N`): No further API changes expected.

---

## 12. Thread Safety

- `LinqToMongoDbOptions` is an immutable record — safe to share across threads.
- `MongoQueryable<T>` instances are **not thread-safe** — do not share a queryable between concurrent callers.
- `MongoTranslator` static methods are stateless and thread-safe.
- `ILinqToMongoDbDiagnostics` implementations **must be thread-safe** — the sink may be called from multiple concurrent translations.

---

## 13. Usage Examples

### Simple filter + sort + pagination
```csharp
var results = await orders
    .AsLinqQueryable()
    .Where(o => o.CustomerId == customerId && o.Status == "pending")
    .OrderByDescending(o => o.CreatedAt)
    .Skip(pageIndex * pageSize)
    .Take(pageSize)
    .ToListAsync(ct);
```

### Projection
```csharp
var summaries = await orders
    .AsLinqQueryable()
    .Where(o => o.Total > 500m)
    .Select(o => new OrderSummary { Id = o.Id, Total = o.Total, Status = o.Status })
    .ToListAsync(ct);
```

### GroupBy with accumulator
```csharp
var stats = await orders
    .AsLinqQueryable()
    .Where(o => o.CreatedAt >= DateTime.UtcNow.AddDays(-30))
    .GroupBy(o => o.Status)
    .Select(g => new { Status = g.Key, Count = g.Count(), TotalValue = g.Sum(o => o.Total) })
    .ToListAsync(ct);
```

### Scalar terminals
```csharp
long pendingCount = await orders.AsLinqQueryable()
    .Where(o => o.Status == "pending")
    .CountAsync(ct);

bool hasOverdue = await orders.AsLinqQueryable()
    .Where(o => o.DueDate < DateTime.UtcNow && o.Status != "completed")
    .AnyAsync(ct);

Order? latest = await orders.AsLinqQueryable()
    .Where(o => o.CustomerId == customerId)
    .OrderByDescending(o => o.CreatedAt)
    .FirstOrDefaultAsync(ct);
```

### MongoTranslator escape hatch
```csharp
// Obtain a FilterDefinition<T> for use in hand-authored driver code
FilterDefinition<Order> filter = MongoTranslator.Filter<Order>(
    o => o.Status == "pending" && o.Total > 100m);

// Compose with a hand-authored $lookup stage not yet supported by LinqToMongoDB
var pipeline = new EmptyPipelineDefinition<Order>()
    .Match(filter)
    .Lookup<Order, Customer, OrderWithCustomer>(
        database.GetCollection<Customer>("customers"),
        o => o.CustomerId, c => c.Id, owc => owc.Customer);
```

### Diagnostics sink
```csharp
public class QueryLogger : ILinqToMongoDbDiagnostics
{
    private readonly ILogger _logger;

    public void OnQueryTranslated(DiagnosticsPayload payload)
    {
        _logger.LogDebug("Query translated in {Ms:F2}ms via {Strategy}",
            TimeSpan.FromTicks(payload.TranslationElapsedTicks).TotalMilliseconds,
            payload.Strategy);
    }

    public void OnQueryExecuted(DiagnosticsPayload payload, Exception? ex)
    {
        if (ex is not null)
            _logger.LogError(ex, "Query execution failed after {Ms:F2}ms",
                TimeSpan.FromTicks(payload.ExecutionElapsedTicks).TotalMilliseconds);
    }
}

var options = new LinqToMongoDbOptions { DiagnosticsSink = new QueryLogger(logger) };
var queryable = collection.AsLinqQueryable(options);
```
