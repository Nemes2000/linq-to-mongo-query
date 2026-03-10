# Sequence Diagram — LinqToMongoDB: Execute (Aggregate Path)

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Use case:** Execute — dispatch a QueryPlan with ExecutionStrategy.Aggregate to IMongoCollection<T>.AggregateAsync
**Trigger:** Internal — called after PlanQuery returns ExecutionStrategy.Aggregate (GroupBy present)
**Class diagram:** `docs/diagrams/linq-to-mongodb-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | `AggregateExecutor<TDocument,TResult>`, `PipelineStageBuilder<T>`, `QueryPlan`, `GroupNode`, `AccumulatorNode`, `AccumulatorKind` |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | AggregateExecutor responsibilities, pipeline stage order, ActivitySource span attributes |
| API spec | `docs/api/linq-to-mongodb-api.md` | `ToListAsync` terminal, v1 supported GroupBy accumulators (Count/Sum/Min/Max/Average) |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | Consumer timeout budget Aggregate=10000ms; retry on MongoCommandException where IsTransient |
| Event spec | N/A | — |

---

## Happy Path — GroupBy + Select with accumulators (ToListAsync)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as AggregateExecutor~TDoc, TResult~
    participant PSB as PipelineStageBuilder~T~
    participant Diag as ILinqToMongoDbDiagnostics
    participant Col as IMongoCollection~TDoc~

    note over Ext: QueryPlan { Strategy=Aggregate } arrives from QueryPlanner.<br/>RewrittenIr has: FilterNode (hoisted), GroupNode (key + accumulators),<br/>optional ProjectionNode (collapsed), optional PaginationNode.

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="aggregate")

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>PSB: Build(queryPlan.RewrittenIr)
    activate PSB
    note over PSB: Builds ordered list of PipelineStageDefinition from IR nodes.<br/>Stage order from rewrite rules (MatchHoistingRule applied in PlanQuery):

    PSB->>PSB: BuildMatchStage(ir.Filter) → { $match: { ... } }
    note over PSB: $match is always first (hoisted by MatchHoistingRule).<br/>Pushes filter to server before grouping — critical for performance.

    PSB->>PSB: BuildSortStage(ir.Sorts) → { $sort: { field: 1|-1 } }
    note over PSB: $sort before $group only if OrderBy was applied before GroupBy.<br/>Omitted if ir.Sorts is empty.

    PSB->>PSB: BuildGroupStage(ir.Group)
    note over PSB: Maps GroupNode to $group stage:<br/>{ $group: { _id: "$keyField",<br/>  count: { $sum: 1 },      // AccumulatorKind.Count<br/>  total: { $sum: "$field" }, // AccumulatorKind.Sum<br/>  min:   { $min: "$field" }, // AccumulatorKind.Min<br/>  max:   { $max: "$field" }, // AccumulatorKind.Max<br/>  avg:   { $avg: "$field" }  // AccumulatorKind.Average<br/>} }

    PSB->>PSB: BuildProjectStage(ir.Projection) → { $project: { ... } }
    note over PSB: Emitted after $group if a Select projection follows GroupBy.<br/>Omitted if ir.Projection is null (collapsed by ProjectCollapsingRule).

    PSB->>PSB: BuildSkipStage(ir.Pagination.Skip) → { $skip: N }
    PSB->>PSB: BuildLimitStage(ir.Pagination.Limit) → { $limit: N }
    note over PSB: Skip always before Limit (enforced by LimitSkipOrderRule in PlanQuery).<br/>Both omitted if ir.Pagination is null.

    PSB-->>Exec: List~PipelineStageDefinition~ (ordered)
    deactivate PSB

    Exec->>Exec: PipelineDefinition~TDoc, TResult~.Create(stages)

    %% ── Driver Call ──
    Exec->>Col: AggregateAsync(pipeline, aggregateOptions, ct)
    activate Col
    note over Col: Consumer's ct forwarded directly.<br/>Recommended consumer timeout: 10000ms for aggregate queries (resilience spec §4.1).

    alt ct cancelled (consumer timeout or request abort)
        Col-->>Exec: OperationCanceledException
        Exec-->>Ext: OperationCanceledException propagated
        Ext->>Ext: StopActivity(Status=Error)
        Ext-->>Consumer: OperationCanceledException
    end

    alt MongoCommandException (IsTransient=true)
        Col-->>Exec: MongoCommandException { IsTransient=true }
        Exec-->>Ext: MongoCommandException propagated
        Ext->>Ext: StopActivity(Status=Error, error.type=MongoCommandException)
        Ext->>Diag: OnQueryExecuted(payload, MongoCommandException)
        Ext-->>Consumer: MongoCommandException
        note over Consumer: Consumer Polly pipeline retries on IsTransient=true.<br/>Max 2 retries, exponential backoff, base 100ms (resilience spec §4.2).
    end

    alt MongoCommandException (IsTransient=false — query error)
        Col-->>Exec: MongoCommandException { IsTransient=false }
        note over Exec: Non-transient: bad field name, invalid stage, type mismatch.<br/>Do NOT retry. Propagate immediately.
        Exec-->>Ext: MongoCommandException propagated
        Ext-->>Consumer: MongoCommandException
    end

    Col-->>Exec: IAsyncCursor~TResult~
    deactivate Col

    %% ── Materialise cursor ──
    Exec->>Exec: cursor.ToListAsync(ct) → List~TResult~
    Exec-->>Ext: List~TResult~
    deactivate Exec

    %% ── Diagnostics ──
    Ext->>Ext: StopActivity(Status=Ok)
    Ext->>Diag: OnQueryTranslated(DiagnosticsPayload { Strategy=Aggregate, TranslationElapsedTicks, ... })
    Diag-->>Ext: void
    Ext->>Diag: OnQueryExecuted(DiagnosticsPayload { ExecutionElapsedTicks }, exception=null)
    Diag-->>Ext: void

    Ext-->>Consumer: List~TResult~
```

---

## Pipeline Stage Order (summary)

```mermaid
flowchart LR
    A["$match (FilterNode)"] --> B["$sort (SortNode list)"]
    B --> C["$group (GroupNode + AccumulatorNodes)"]
    C --> D["$project (ProjectionNode, if present)"]
    D --> E["$skip (PaginationNode.Skip, if present)"]
    E --> F["$limit (PaginationNode.Limit, if present)"]
```

> Stage order is determined by the rewrite rules in `PlanQuery`. `MatchHoistingRule` guarantees `$match` is always first. `LimitSkipOrderRule` guarantees `$skip` precedes `$limit`.

---

## Error Path — Unsupported accumulator (defensive, v1 scope)

```mermaid
sequenceDiagram
    autonumber
    participant Ext as MongoQueryableExtensions
    participant PSB as PipelineStageBuilder~T~

    note over PSB: Should not reach here in v1 — AccumulatorKind is exhaustive.<br/>Defensive guard for future extension without updating BuildGroupStage.

    Ext->>PSB: Build(ir)
    activate PSB
    PSB->>PSB: BuildGroupStage(ir.Group) — encounters unknown AccumulatorKind
    PSB-->>Ext: throw LinqTranslationException { ExpressionNodeType="UnknownAccumulatorKind",<br/>Message="AccumulatorKind 'X' has no MongoDB mapping in PipelineStageBuilder" }
    deactivate PSB
    Ext-->>Ext: StopActivity(Status=Error)
```

---

## Notes

- **Consumer timeout:** recommended 10000ms for aggregate queries (resilience spec §4.1) — aggregation pipelines over large collections can be significantly slower than Find. Consumers must set this on the `CancellationTokenSource` before calling `ToListAsync`.
- **Retry:** only `MongoCommandException` where `IsTransient=true` should be retried. `IsTransient=false` indicates a query structural error (bad field path, wrong type) — retrying will reproduce the same error.
- **$match first — always:** the `MatchHoistingRule` in `PlanQuery` guarantees the filter is pushed to the server before the `$group` stage. Skipping this optimisation would force MongoDB to group the full collection before filtering, causing severe performance degradation.
- **TResult vs TDocument:** `AggregateExecutor<TDocument, TResult>` uses two type parameters because a `GroupBy + Select` query projects into a different result type (`TResult`) than the source collection type (`TDocument`).
- **Activity span:** `linq_to_mongodb.execute` with `db.operation=aggregate`. The full `PipelineDefinition` as BSON is only included in `db.statement` when `IncludeValuesInDiagnostics=true`.
- **Next:** `linq-to-mongodb-sequence-execute-scalar.md` covers Count / Any / First / Single paths.
