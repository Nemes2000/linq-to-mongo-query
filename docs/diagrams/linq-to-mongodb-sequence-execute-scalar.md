# Sequence Diagram — LinqToMongoDB: Execute (Scalar Path)

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Use case:** Execute — dispatch a QueryPlan with ExecutionStrategy.Scalar to the appropriate scalar driver call
**Trigger:** Internal — called after PlanQuery returns ExecutionStrategy.Scalar
**Class diagram:** `docs/diagrams/linq-to-mongodb-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | `ScalarExecutor<T>`, `QueryPlan`, `TerminalKind` enum, `FilterDefinitionBuilder<T>` |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | ScalarExecutor responsibilities, Single/SingleOrDefault Limit(2) invariant |
| API spec | `docs/api/linq-to-mongodb-api.md` | `CountAsync`, `LongCountAsync`, `AnyAsync`, `FirstOrDefaultAsync`, `SingleAsync`, `SingleOrDefaultAsync` signatures |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | Consumer timeout budget Find=3000ms (scalar calls use Find-equivalent budget) |
| Event spec | N/A | — |

---

## Happy Path — CountAsync / LongCountAsync

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: CountAsync(source, ct) or LongCountAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=Count or LongCount }

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="count_documents")

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    activate FB
    FB-->>Exec: FilterDefinition~T~
    deactivate FB

    Exec->>Col: CountDocumentsAsync(filter, countOptions, ct)
    activate Col
    note over Col: Consumer ct forwarded. Recommended timeout 3000ms (resilience spec §4.1).
    Col-->>Exec: long (document count)
    deactivate Col

    Exec-->>Ext: long
    deactivate Exec

    Ext->>Ext: StopActivity(Status=Ok)
    Ext-->>Consumer: long (count of matching documents)
    deactivate Ext
```

---

## Happy Path — AnyAsync

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: AnyAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=Any }

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="count_documents")

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    FB-->>Exec: FilterDefinition~T~

    Exec->>Col: CountDocumentsAsync(filter, CountOptions{Limit=1}, ct)
    activate Col
    note over Col: Limit=1 is critical — stops server scan after first match.<br/>Avoids full collection scan for existence check.
    Col-->>Exec: long (0 or 1)
    deactivate Col

    Exec->>Exec: result > 0 → bool
    Exec-->>Ext: bool
    deactivate Exec

    Ext->>Ext: StopActivity(Status=Ok)
    Ext-->>Consumer: bool (true if any document matches)
    deactivate Ext
```

---

## Happy Path — FirstOrDefaultAsync (Scalar path)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant SB as SortDefinitionBuilder~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: FirstOrDefaultAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=FirstOrDefault }

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="find")

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    FB-->>Exec: FilterDefinition~T~

    Exec->>SB: Build(queryPlan.RewrittenIr.Sorts)
    SB-->>Exec: SortDefinition~T~

    Exec->>Col: FindAsync(filter, FindOptions{Limit=1, Sort=sort}, ct)
    activate Col
    Col-->>Exec: IAsyncCursor~T~
    deactivate Col

    Exec->>Exec: cursor.FirstOrDefaultAsync(ct) → T?
    Exec-->>Ext: T? (null if no match)
    deactivate Exec

    Ext->>Ext: StopActivity(Status=Ok)
    Ext-->>Consumer: T?
    deactivate Ext
```

---

## Happy Path — SingleOrDefaultAsync (implicit Limit=2)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: SingleOrDefaultAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=SingleOrDefault }<br/>QueryPlanner injected implicit PaginationNode { Limit=2 } (see PlanQuery diagram).

    Ext->>Ext: StartActivity("linq_to_mongodb.execute", db.operation="find")

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    FB-->>Exec: FilterDefinition~T~

    Exec->>Col: FindAsync(filter, FindOptions{Limit=2}, ct)
    activate Col
    note over Col: Limit=2 allows detection of >1 match without full collection scan.<br/>Domain invariant from service spec §2 (enforced in QueryPlanner).
    Col-->>Exec: IAsyncCursor~T~
    deactivate Col

    Exec->>Exec: results = cursor.ToListAsync(ct) → List~T~

    alt results.Count == 0
        Exec-->>Ext: null (default)
        Ext-->>Consumer: null
    else results.Count == 1
        Exec-->>Ext: results[0]
        Ext-->>Consumer: T (single match)
    else results.Count == 2
        Exec-->>Ext: throw InvalidOperationException("Sequence contains more than one element")
        Ext-->>Consumer: InvalidOperationException
        note over Consumer: Consumer should use FirstOrDefaultAsync if multiple results are acceptable.
    end
    deactivate Exec

    Ext->>Ext: StopActivity(Status=Ok or Error)
    deactivate Ext
```

---

## Happy Path — SingleAsync (throws on empty or multiple)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: SingleAsync(source, ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=Single }<br/>Implicit Limit=2 injected by QueryPlanner.

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>Col: FindAsync(filter, FindOptions{Limit=2}, ct)
    Col-->>Exec: IAsyncCursor~T~
    Exec->>Exec: results = cursor.ToListAsync(ct)

    alt results.Count == 0
        Exec-->>Ext: throw InvalidOperationException("Sequence contains no elements")
        Ext-->>Consumer: InvalidOperationException
    else results.Count == 1
        Exec-->>Ext: results[0]
        Ext-->>Consumer: T
    else results.Count == 2
        Exec-->>Ext: throw InvalidOperationException("Sequence contains more than one element")
        Ext-->>Consumer: InvalidOperationException
    end
    deactivate Exec
    deactivate Ext
```

---

## Happy Path — Distinct (DistinctAsync)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant FB as FilterDefinitionBuilder~T~
    participant Col as IMongoCollection~T~

    Consumer->>Ext: ToListAsync(source.Distinct(), ct)
    activate Ext
    note over Ext: QueryPlan { Strategy=Scalar, Terminal=Distinct }<br/>A preceding Select(x => x.Field) produces the field to distinct on.

    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec

    Exec->>FB: Build(queryPlan.RewrittenIr.Filter)
    FB-->>Exec: FilterDefinition~T~

    Exec->>Col: DistinctAsync~TField~(fieldName, filter, distinctOptions, ct)
    activate Col
    note over Col: fieldName resolved from ProjectionNode.IncludedFields[0]<br/>set during TranslateQuery (Select before Distinct).
    Col-->>Exec: IAsyncCursor~TField~
    deactivate Col

    Exec->>Exec: cursor.ToListAsync(ct) → List~TField~
    Exec-->>Ext: List~TField~
    deactivate Exec

    Ext-->>Consumer: List~TField~
    deactivate Ext
```

---

## Error Path — Cancellation / Connection failure (all scalar terminals)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Exec as ScalarExecutor~T~
    participant Col as IMongoCollection~T~
    participant Diag as ILinqToMongoDbDiagnostics

    Consumer->>Ext: CountAsync(source, ct)
    activate Ext
    Ext->>Exec: ExecuteAsync(queryPlan, collection, ct)
    activate Exec
    Exec->>Col: CountDocumentsAsync(filter, options, ct)
    activate Col

    alt ct cancelled
        Col-->>Exec: OperationCanceledException
        Exec-->>Ext: OperationCanceledException
        Ext->>Ext: StopActivity(Status=Error)
        Ext-->>Consumer: OperationCanceledException
    else MongoConnectionException (transient)
        Col-->>Exec: MongoConnectionException
        Exec-->>Ext: MongoConnectionException
        Ext->>Ext: StopActivity(Status=Error)
        Ext->>Diag: OnQueryExecuted(payload, MongoConnectionException)
        Ext-->>Consumer: MongoConnectionException
        note over Consumer: Polly pipeline: retry up to 2 times, exponential backoff base 100ms.
    end
    deactivate Col
    deactivate Exec
    deactivate Ext
```

---

## Scalar Terminal → Driver Call Mapping

| TerminalKind | Driver call | Notes |
|---|---|---|
| `Count` / `LongCount` | `CountDocumentsAsync(filter, null, ct)` | Returns `long` |
| `Any` | `CountDocumentsAsync(filter, CountOptions{Limit=1}, ct)` | `result > 0` → `bool`; Limit=1 avoids full scan |
| `First` | `FindAsync(filter, FindOptions{Limit=1}, ct)` → `FirstOrDefaultAsync` | Throws `InvalidOperationException` if null |
| `FirstOrDefault` | `FindAsync(filter, FindOptions{Limit=1}, ct)` → `FirstOrDefaultAsync` | Returns null if empty |
| `Single` | `FindAsync(filter, FindOptions{Limit=2}, ct)` → `ToListAsync` | Throws if 0 or 2+ results |
| `SingleOrDefault` | `FindAsync(filter, FindOptions{Limit=2}, ct)` → `ToListAsync` | Returns null if 0; throws if 2+ results |
| `Distinct` | `DistinctAsync<TField>(fieldName, filter, null, ct)` | `Select` before `Distinct` required |

---

## Notes

- **Limit=1 for Any:** using `CountDocumentsAsync` with `Limit=1` stops the server scan after finding the first match. This is significantly faster than counting all documents when only existence is needed.
- **Limit=2 for Single/SingleOrDefault:** the implicit `PaginationNode { Limit=2 }` injected by `QueryPlanner` allows detection of multiple results without scanning beyond the second document. This satisfies the domain invariant from service spec §2.
- **Consumer timeout:** all scalar terminals use the same recommended 3000ms timeout as Find queries (resilience spec §4.1).
- **All errors propagate unchanged:** `ScalarExecutor<T>` never wraps exceptions. `OperationCanceledException`, `MongoConnectionException`, `InvalidOperationException` reach the consumer unmodified.
- **Activity span:** `linq_to_mongodb.execute` with `db.operation` set per the mapping table above.
