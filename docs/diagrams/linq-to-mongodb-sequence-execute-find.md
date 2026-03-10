# Sequence Diagram — LinqToMongoDB: Execute (Find Path)

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Use case:** Execute — dispatch a QueryPlan with ExecutionStrategy.Find to IMongoCollection<T>.FindAsync
**Trigger:** Internal — called after PlanQuery returns ExecutionStrategy.Find
**Class diagram:** `docs/diagrams/linq-to-mongodb-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | `FindExecutor<T>`, `FilterDefinitionBuilder<T>`, `SortDefinitionBuilder<T>`, `QueryPlan`, `DiagnosticsPayload` |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | FindExecutor responsibilities, ActivitySource span names, ILinqToMongoDbDiagnostics contract |
| API spec | `docs/api/linq-to-mongodb-api.md` | `ToListAsync`, `FirstAsync`, `FirstOrDefaultAsync` terminal signatures, `CancellationToken` contract |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | No library-internal timeout on driver call — consumer ct propagated; consumer timeout budget Find=3000ms |
| Event spec | N/A | — |

---

## Happy Path — ToListAsync (Find strategy)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as FindExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant SB as SortDefinitionBuilder~T~
    participant Diag as ILinqToMongoDbDiagnostics
    participant Col as IMongoCollection~T~

    note over Ext: QueryPlan { Strategy=Find } arrives from QueryPlanner.<br/>Consumer CancellationToken (ct) propagated throughout.

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="find")
    note over Ext: OTel Activity child of linq_to_mongodb.translate span.<br/>db.system=mongodb, db.mongodb.collection tagged.

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    %% ── Build FilterDefinition ──
    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    activate FB
    note over FB: Recursively maps FilterNode hierarchy to Builders~T~.Filter calls:<br/>EqualNode → Filter.Eq · AndNode → Filter.And · InNode → Filter.In<br/>RegexNode → Filter.Regex · NotNode → Filter.Not · etc.
    FB-->>Exec: FilterDefinition~T~
    deactivate FB

    %% ── Build SortDefinition ──
    Exec->>SB: Build(queryPlan.RewrittenIr.Sorts)
    activate SB
    note over SB: Maps List~SortNode~ to Builders~T~.Sort.Combine(...).<br/>Empty list → SortDefinition~T~.Empty (no sort applied).
    SB-->>Exec: SortDefinition~T~
    deactivate SB

    %% ── Build FindOptions ──
    Exec->>Exec: BuildFindOptions(queryPlan.RewrittenIr.Pagination, queryPlan.RewrittenIr.Projection)
    note over Exec: FindOptions~T~ { Limit=N, Skip=M, Projection=ProjectionDefinition~T~ }.<br/>Limit and Skip from PaginationNode (null means no limit/skip applied).

    %% ── Driver Call ──
    Exec->>Col: FindAsync(filter, findOptions, ct)
    activate Col
    note over Col: Consumer's ct is forwarded directly — includes request timeout<br/>(recommended 3000ms per resilience spec §4.1). Library adds no extra timeout here.

    alt ct cancelled (consumer request aborted or timeout fired)
        Col-->>Exec: OperationCanceledException
        Exec-->>Ext: OperationCanceledException propagated
        Ext->>Ext: StopActivity(Status=Error, error.type=OperationCanceled)
        Ext-->>Consumer: OperationCanceledException
    end

    alt MongoConnectionException (transient)
        Col-->>Exec: MongoConnectionException
        Exec-->>Ext: MongoConnectionException propagated
        Ext->>Ext: StopActivity(Status=Error, error.type=MongoConnectionException)
        Ext->>Diag: OnQueryExecuted(payload, MongoConnectionException)
        Ext-->>Consumer: MongoConnectionException
        note over Consumer: Consumer's Polly pipeline should retry on MongoConnectionException.<br/>See resilience spec §4.2 — max 2 retries, exponential backoff base 100ms.
    end

    Col-->>Exec: IAsyncCursor~T~
    deactivate Col

    %% ── Materialise cursor ──
    Exec->>Exec: cursor.ToListAsync(ct) — drain cursor into List~T~
    Exec-->>Ext: List~T~
    deactivate Exec

    %% ── Diagnostics ──
    Ext->>Ext: StopActivity(Status=Ok)
    Ext->>Ext: record ExecutionElapsedTicks
    Ext->>Diag: OnQueryTranslated(DiagnosticsPayload { ExpressionSummary, TranslatedQuery, Strategy=Find, TranslationElapsedTicks })
    Diag-->>Ext: void
    Ext->>Diag: OnQueryExecuted(DiagnosticsPayload { ..., ExecutionElapsedTicks }, exception=null)
    Diag-->>Ext: void
    note over Diag: DiagnosticsPayload.TranslatedQuery = BsonDocument.Empty<br/>unless IncludeValuesInDiagnostics=true (default: false).

    Ext-->>Consumer: List~T~
```

---

## Variant — FirstOrDefaultAsync (Find strategy, Limit=1)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as FindExecutor~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: FirstOrDefaultAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan.Terminal = TerminalKind.FirstOrDefault.<br/>FindExecutor applies implicit Limit=1 via FindOptions.

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec
    Exec->>Exec: BuildFindOptions — Limit=1 (from PaginationNode or implicit)
    Exec->>Col: FindAsync(filter, FindOptions{Limit=1}, ct)
    activate Col
    Col-->>Exec: IAsyncCursor~T~
    deactivate Col
    Exec->>Exec: cursor.FirstOrDefaultAsync(ct) → T? (null if empty)
    Exec-->>Ext: T?
    deactivate Exec
    Ext-->>Consumer: T? (null if no matching document)
    deactivate Ext
```

---

## Variant — FirstAsync (throws if empty)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as FindExecutor~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: FirstAsync(source, ct)
    activate Ext
    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec
    Exec->>Col: FindAsync(filter, FindOptions{Limit=1}, ct)
    Col-->>Exec: IAsyncCursor~T~
    Exec->>Exec: cursor.FirstOrDefaultAsync(ct) → result

    alt result == null (no matching document)
        Exec-->>Ext: throw InvalidOperationException("Sequence contains no elements")
        Ext-->>Consumer: InvalidOperationException
    end

    Exec-->>Ext: T (non-null)
    deactivate Exec
    Ext-->>Consumer: T
    deactivate Ext
```

---

## Notes

- **Consumer timeout:** the library propagates `ct` directly to `IMongoCollection<T>.FindAsync`. Consumers should create a linked `CancellationTokenSource` with their timeout budget (recommended 3000ms for Find per resilience spec §4.1) before calling `ToListAsync`.
- **Retry responsibility:** `MongoConnectionException` propagates to the consumer unchanged. The consumer's Polly pipeline (see resilience spec §4.2) handles retry with exponential backoff (base 100ms, cap 2000ms, max 2 retries).
- **No driver ownership:** `LinqToMongoDB` never creates or disposes the `IMongoCollection<T>` — connection lifecycle is entirely the consumer's responsibility.
- **Activity span:** `linq_to_mongodb.execute` child span wraps the entire `ExecuteAsync` call. `db.statement` attribute (the translated BSON filter) is only included when `IncludeValuesInDiagnostics=true`.
- **DiagnosticsPayload timing:** `TranslationElapsedTicks` is from `TranslateQuery + PlanQuery`. `ExecutionElapsedTicks` starts when `FindAsync` is called and stops when the cursor is fully drained.
- **Next:** `linq-to-mongodb-sequence-execute-aggregate.md` covers the Aggregate path.
