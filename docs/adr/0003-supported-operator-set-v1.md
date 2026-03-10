# 0003 — Scope the v1 LINQ Operator Set to Core Query Patterns; Defer Multi-Collection and Reduce Operators

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` must translate .NET LINQ expression trees into MongoDB driver calls. The full .NET standard query operator surface (`System.Linq.Enumerable` + `System.Linq.Queryable`) contains over 50 distinct operators, many of which have no direct MongoDB equivalent or require multi-stage aggregation pipelines of significant complexity.

Supporting every LINQ operator before the first release would:
- Delay delivery indefinitely (e.g. `Join`/`GroupJoin` require `$lookup` with correlated sub-pipelines; `SelectMany` requires `$unwind`; `Aggregate` with seed requires `$reduce` — each is a substantial independent effort).
- Force the IR node hierarchy to model operators that have poor MongoDB performance characteristics and are rarely used in document-store query patterns.
- Make it impossible to ship a stable, tested v1 NuGet package.

At the same time, shipping too narrow a set (e.g. `Where`-only) would make the library unusable in real applications and force consumers back to hand-authored driver code for basic pagination or sorting.

A deliberate v1 operator set must be defined, documented, and enforced. Any unsupported operator must throw `NotSupportedLinqOperatorException` at execution time with a clear message referencing the operator name and the version in which support is planned.

## Decision

We will support the following LINQ operators in v1, and no others. Anything outside this set throws `NotSupportedLinqOperatorException` with a message indicating the target version for support.

**v1 supported operators:**

| Category | Operators | MongoDB mapping |
|---|---|---|
| Filtering | `Where` | `$match` / `Find` filter |
| Projection | `Select` (field selection and simple computed fields) | `$project` |
| Sorting | `OrderBy`, `OrderByDescending`, `ThenBy`, `ThenByDescending` | `$sort` / `Find` sort |
| Pagination | `Take`, `Skip` | `$limit`, `$skip` / `Find` limit+skip |
| Grouping | `GroupBy` (single key, with `Count`/`Sum`/`Min`/`Max`/`Average` accumulators) | `$group` |
| Scalar terminals | `Count`, `LongCount`, `Any`, `First`, `FirstOrDefault`, `Single`, `SingleOrDefault` | `CountDocuments`, `Find().Limit(1)`, etc. |
| Set / membership | `Distinct`, `Contains` (element-in-collection, translates to `$in`) | `$group`/`Distinct`, `$in` |

**Deferred to v2 (not supported in v1):**
- `Join`, `GroupJoin` — requires `$lookup` with full pipeline sub-query
- `SelectMany` — requires `$unwind`
- `Aggregate` with seed (fold/reduce) — requires `$reduce`
- `Zip`, `SequenceEqual`, `ToLookup` — no meaningful MongoDB aggregation equivalent
- `Except`, `Intersect`, `Union` — require multi-pass or `$setDifference`/`$setIntersection`
- `Sum`, `Min`, `Max`, `Average` as top-level terminals (without `GroupBy`) — deferred until scalar aggregation pipeline is implemented

## Alternatives Considered

### Support all standard query operators in v1

Implement the full `Queryable` surface including `Join`, `GroupJoin`, `SelectMany`, `Aggregate`, `Zip`, `Intersect`, `Union`, `Except`.

**Rejected because:** `Join` alone requires a correct implementation of `$lookup` with correlated sub-pipelines, handling of reference type equality semantics, and IR nodes for multi-collection queries — a scope comparable to the rest of v1 combined. Attempting full coverage before the core translation pipeline is proven stable would result in a large, undertested release with high defect risk. The IR and `IQueryProvider` design (ADR 0001, ADR 0002) must be stable before extending to complex operators.

### Support only Where and OrderBy (minimal read path)

Ship v1 with only filtering and sorting — no projection, no pagination, no grouping, no scalar terminals.

**Rejected because:** This is not useful for real applications. Pagination (`Take`/`Skip`) and projection (`Select`) are required for every list endpoint. Scalar terminals (`Count`, `Any`, `First`) are called in virtually every business logic method. A library that forces consumers to drop back to raw driver code for these operations provides insufficient value to justify adoption.

### Let consumers opt in to unsupported operators via a raw-BsonDocument escape hatch instead of defining a version boundary

Rather than defining which operators are v1 vs v2, expose a `UseRawStage(BsonDocument)` method that consumers can use to inject unsupported pipeline stages inline.

**Rejected because:** This does not solve the problem of what the `IQueryProvider` does when it encounters an unsupported LINQ operator in the expression tree — it still must throw or silently drop it. A `UseRawStage` escape hatch is a useful addition (planned for v1.1) but does not replace the need for a defined operator scope. Silent dropping of unsupported operators would be a correctness bug; the library must fail loudly.

## Consequences

**Positive:**
- v1 delivers a useful, production-quality operator set covering the overwhelming majority of read query patterns in document-store applications.
- The operator scope is small enough to achieve 100% unit and integration test coverage before release.
- `NotSupportedLinqOperatorException` with a target-version message gives consumers clear guidance and avoids silent incorrect results.
- The IR node hierarchy can be designed for the v1 set without premature generalisation for operators not yet implemented.
- The v1 scope is a strict subset of what the IR and `IQueryProvider` architecture can support — no architectural rework needed when v2 operators are added.

**Negative / trade-offs:**
- Consumers who need `Join`, `SelectMany`, or set operators cannot use the library for those query shapes in v1 — they must fall back to MongoDB.Driver's fluent API. This limits the addressable query surface at launch.
- `Sum`, `Min`, `Max`, `Average` as top-level terminals (e.g. `queryable.Sum(x => x.Price)`) are not supported in v1; consumers must use `GroupBy` with accumulators or hand-author the aggregation pipeline.
- The v2 roadmap creates a public commitment — consumers who adopt v1 on the expectation of v2 operators need those to ship on schedule.

**Neutral:**
- The v1 operator list must be published in the README and NuGet package description so consumers can evaluate fit before adopting.
- `GroupBy` support in v1 is limited to single-key grouping with standard accumulators. Compound-key grouping and custom accumulator expressions are deferred to v2.
- The `NotSupportedLinqOperatorException` message format must be stable across versions — it becomes part of the observable error contract.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
