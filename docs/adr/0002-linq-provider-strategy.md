# 0002 — Implement IQueryable<T> / IQueryProvider as Primary Surface with Expression<T> Escape Hatch

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` must expose a public API that lets consumers express MongoDB queries using idiomatic C# LINQ syntax against an `IMongoCollection<T>`. Two fundamentally different design philosophies exist for this surface:

1. **Full LINQ provider** — implement `IQueryable<T>` and `IQueryProvider` so that consumers write natural method-chain or query-expression LINQ against a queryable collection wrapper. The library intercepts execution at `IQueryProvider.Execute` / `IQueryProvider.CreateQuery`, translates the accumulated expression tree, and dispatches the MongoDB driver call.

2. **Explicit expression acceptance** — expose static or extension methods that accept raw `Expression<Func<T, bool>>` predicates, `Expression<Func<T, TKey>>` key selectors, and explicit pagination/sort parameters. Consumers must decompose their queries by hand and call discrete methods (`Translate.Filter(expr)`, `Translate.Sort(keyExpr)`, etc.).

3. **Both surfaces** — implement the full `IQueryable<T>` provider as the primary ergonomic surface *and* expose the explicit-expression overloads as a secondary, lower-level escape hatch for advanced consumers who need direct access to translated `FilterDefinition<T>` or `PipelineDefinition<T,TResult>` objects without executing a query.

The decision affects developer ergonomics, implementation complexity, the scope of LINQ operators the library must support, and whether the library can be adopted incrementally alongside existing hand-authored driver code.

Constraints:
- The library targets developers already familiar with LINQ; forcing them to decompose queries manually negates the core value proposition.
- `IQueryProvider` implementation is non-trivial: it must handle deferred execution, `IQueryable<T>` re-wrapping on intermediate operators, and correct materialization for terminal operators (`First`, `Count`, `ToList`, `ToListAsync`).
- The explicit-expression surface is independently useful for consumers who have existing `FilterDefinition<T>` pipelines and want to augment them with a translated predicate.

## Decision

We will implement `IQueryable<T>` / `IQueryProvider` as the primary public surface (via a `MongoQueryable<T>` wrapper returned from `IMongoCollection<T>.AsLinqQueryable()`), and additionally expose explicit `Expression<T>` translation overloads on a static `MongoTranslator` class as a secondary escape hatch. The `IQueryProvider` intercepts execution, converts the full expression tree through the IR pipeline (ADR 0001), and dispatches the optimal MongoDB driver call.

## Alternatives Considered

### Explicit Expression<T> acceptance only (no IQueryProvider)

Expose only discrete translation methods: `MongoTranslator.Filter<T>(Expression<Func<T, bool>>)`, `MongoTranslator.Sort<T>(Expression<Func<T, TKey>>)`, etc. Consumers compose calls manually and execute via the driver directly.

**Rejected because:** This destroys the primary ergonomic goal — consumers cannot write a single fluent LINQ chain; they must manually decompose every query into its constituent parts. Multi-operator queries (`Where + OrderBy + Take + Select`) require multiple separate calls and manual composition, reintroducing the verbosity that `LinqToMongoDB` exists to eliminate. It also prevents the `QueryPlanner` from seeing the full query shape at once, limiting optimisation.

### Wrap MongoDB.Driver's built-in IQueryable (LINQ3 provider)

Return `IMongoCollection<T>.AsQueryable()` from the driver and intercept or decorate it, rather than implementing `IQueryProvider` from scratch.

**Rejected because:** The driver's `IQueryProvider` is sealed and not designed to be decorated. Wrapping it would intercept only a subset of calls and produce unpredictable behaviour when the driver's own translator handles nodes that `LinqToMongoDB` has not intercepted. This approach cannot guarantee that our IR and `QueryPlanner` are in the execution path. See also ADR 0001 — the custom IR pipeline requires full ownership of `IQueryProvider.Execute`.

### Source-generator approach (compile-time translation)

Use a Roslyn source generator or interceptor (C# 12 intercept attribute) to translate LINQ query expressions at compile time into MongoDB driver calls, eliminating the runtime `IQueryProvider` entirely.

**Rejected because:** Compile-time interception of arbitrary LINQ expressions is not stable in C# 12 interceptors (the API is marked `experimental`). Source generators cannot intercept method calls on runtime types. This would impose a significant build-time toolchain requirement, prevent dynamic predicate composition (a common runtime pattern), and dramatically narrow the set of supported query shapes. It is a viable future optimisation for hot paths but not a v1 strategy.

## Consequences

**Positive:**
- Consumers write completely natural LINQ syntax: `collection.AsLinqQueryable().Where(x => x.Age > 18).OrderBy(x => x.Name).Take(10)` — zero API friction.
- The `IQueryProvider` receives the full accumulated expression tree at execution time, giving the `QueryPlanner` complete query shape visibility for optimal driver call selection.
- The explicit `MongoTranslator` escape hatch allows consumers to obtain a `FilterDefinition<T>` or `BsonDocument` pipeline from a LINQ expression without executing it — useful for incremental adoption alongside existing driver code.
- Async terminal operators (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`) integrate naturally via extension methods on `IQueryable<T>` that call through to the `IQueryProvider`.

**Negative / trade-offs:**
- `IQueryProvider` implementation is the most complex part of the library. Every standard LINQ operator that changes the element type (`Select`, `GroupBy`, `Join`) requires careful re-wrapping in a new `MongoQueryable<TResult>` to preserve the provider chain — subtle bugs are easy to introduce.
- Deferred execution semantics (`IQueryable<T>` is lazy) mean that translation and driver dispatch happen at materialisation time (`ToList`, `foreach`, `await foreach`), not at query construction time. Errors surface late unless consumers call `ToListAsync` promptly.
- Supporting `IQueryable<T>` creates an implicit contract to handle the full standard query operator set. Operators not yet supported must throw a clear `NotSupportedLinqOperatorException` at execution time rather than compile time — consumers only discover unsupported operators at runtime.
- Two public surfaces (`AsLinqQueryable()` + `MongoTranslator`) require documentation and discoverability effort to avoid consumer confusion about which to use.

**Neutral:**
- The `IQueryProvider` must be registered as a singleton or stateless object — it holds no per-query state. Query state lives on the `IQueryable<T>` expression tree itself.
- Async support requires the library to expose its own `IAsyncQueryProvider` extension (following the pattern of EF Core's `EntityFrameworkQueryableExtensions`) since `IQueryProvider` is synchronous by design.
- The `MongoQueryable<T>` type is an implementation detail and should not appear in the public API surface beyond the return type of `AsLinqQueryable()`.
- `MongoQueryable<T>` must implement `IOrderedQueryable<T>` in addition to `IQueryable<T>`. The standard `Queryable.OrderBy` / `Queryable.ThenBy` extension methods internally cast the result of `IQueryProvider.CreateQuery<T>()` to `IOrderedQueryable<T>` before returning it to the caller. Without this interface, sort chaining (`OrderBy(...).ThenBy(...)`) fails at runtime with an `InvalidCastException`. The interface adds no behavioural obligations beyond the cast — the provider implementation is identical.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
