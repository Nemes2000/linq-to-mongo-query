# 0001 — Use a Custom IR Node Hierarchy Between Expression Visitor and MongoDB Driver

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` must translate .NET `System.Linq.Expressions` trees into MongoDB driver constructs (`FilterDefinition<T>`, `PipelineDefinition<T,TResult>`, `SortDefinition<T>`, etc.). The translation pipeline requires a layer that sits between the LINQ expression visitor (which understands C# semantics) and the driver execution layer (which understands MongoDB semantics).

Two structural approaches exist for this intermediate layer:

1. **Emit driver constructs directly** during expression tree traversal — the visitor produces `FilterDefinitionBuilder<T>` calls, `BsonDocument` objects, or `PipelineStageDefinition` instances inline as it walks the tree.
2. **Produce a typed IR node hierarchy** during traversal — the visitor emits language-neutral query nodes (e.g. `FilterNode`, `ProjectionNode`, `SortNode`, `GroupStageNode`) that are later consumed by a separate `QueryPlanner` and `Executor`.

The chosen approach affects testability, the ability to apply query optimisation passes (e.g. collapsing consecutive `$project` stages, rewriting `$match` before `$sort`), and how tightly the translation logic is coupled to MongoDB.Driver's API surface.

Constraints:
- The library must be unit-testable without a live MongoDB instance.
- The `QueryPlanner` must be able to select between `Find` and `Aggregate` paths based on the full shape of the query, which requires seeing the whole query before emitting any driver call.
- The public API must support future operators (write operations, `$lookup`, `$facet`) without restructuring the visitor.

## Decision

We will implement a custom, typed IR node hierarchy in `LinqToMongoDB.Domain`. The expression visitor produces IR nodes; the `QueryPlanner` in `LinqToMongoDB.Application` analyses the IR and selects an execution strategy; the Infrastructure layer converts IR nodes to MongoDB.Driver definitions. No MongoDB.Driver types appear in Domain or Application projects.

## Alternatives Considered

### Direct BsonDocument / FilterDefinitionBuilder emission during traversal

The visitor directly calls `Builders<T>.Filter.Eq(...)`, `Builders<T>.Sort.Ascending(...)`, etc. as it visits each expression node, accumulating driver objects in a mutable stack.

**Rejected because:** This couples the visitor tightly to MongoDB.Driver's generic type system, making it impossible to unit-test translation logic without a driver context. It also prevents the `QueryPlanner` from inspecting the full query shape before committing to a driver path — for example, determining whether a `GroupBy` requires `Aggregate` vs `Find` requires seeing the entire query before emitting anything. Applying rewrite rules (e.g. collapsing two consecutive `$project` stages) becomes nearly impossible once driver objects are already constructed.

### Reuse MongoDB.Driver's internal LINQ provider (driver-native IQueryable)

MongoDB.Driver 2.x ships a built-in LINQ3 provider (`AsQueryable()`). We could wrap or extend it rather than writing a new translator.

**Rejected because:** The driver's LINQ provider is not designed as a public extension point; its internals are not part of the stable API surface and change between minor versions. Wrapping it would create a fragile dependency on internal types. It also does not expose the query plan or IR for inspection, making custom optimisation passes and diagnostics impossible. The goal of `LinqToMongoDB` is precisely to provide a controllable, auditable translation layer that the driver's own provider does not offer.

### Produce BsonDocument pipeline stages as the IR

Use `BsonDocument` objects as the intermediate format (i.e. the IR *is* raw BSON) rather than a typed node hierarchy.

**Rejected because:** `BsonDocument` is stringly typed — mistakes in stage shape are not caught at compile time and are invisible to optimisation passes that would need to pattern-match on known stage types. Unit tests asserting IR correctness become brittle string/BSON comparisons. A typed node hierarchy catches structural errors at compile time and enables exhaustive pattern matching in the `QueryPlanner`.

## Consequences

**Positive:**
- Domain and Application layers have zero dependency on MongoDB.Driver — fully unit-testable with xUnit and no infrastructure.
- `QueryPlanner` sees the complete IR before emitting any driver call, enabling global optimisations (stage collapsing, `$match` hoisting, `Find`-vs-`Aggregate` selection).
- IR nodes are a stable internal contract; MongoDB.Driver version upgrades only affect `LinqToMongoDB.Infrastructure`, not Domain or Application.
- Diagnostics and query plan inspection are first-class: the IR can be serialised and returned to the consumer's diagnostics sink independently of the driver representation.
- The IR is an extension point — new MongoDB operators map to new IR node types without changing the visitor or executor interfaces.

**Negative / trade-offs:**
- More code to write and maintain: IR node hierarchy, visitor → IR mapping, IR → driver mapping are three distinct translation steps vs. one.
- Increased initial complexity — contributors must understand the IR contract before adding support for a new LINQ operator.
- Memory overhead: each translated query allocates IR node objects in addition to driver definition objects (acceptable for query-frequency workloads; measurable allocation impact for extremely high-frequency, short-lived queries).

**Neutral:**
- The IR design must be versioned internally — adding new node types is non-breaking, but removing or restructuring existing ones is a breaking change to any consumer that inspects the IR via the diagnostics sink.
- The boundary between Domain IR nodes and Application plan nodes (e.g. `QueryPlan`, `ExecutionStrategy`) must be defined clearly to avoid context bleed.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
