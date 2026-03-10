# State Diagram — LinqToMongoDB: QueryIR

**Status:** Draft
**Date:** 2026-03-09
**Service:** linq-to-mongodb
**Entity:** QueryIR
**State attribute:** `IsImmutable: bool` (false = Building; true = Immutable) + lifecycle position tracked by caller
**Aggregate root:** Yes

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | QueryIR attributes, With* methods, IsImmutable flag |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | TranslateQuery/PlanQuery use cases, immutability invariant, MaxExpressionDepth=64 guard |
| API spec | `docs/api/linq-to-mongodb-api.md` | LinqTranslationException, NotSupportedLinqOperatorException, terminal method signatures |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | TranslationTimeoutMs=500ms guard, exception propagation contract |
| Sequence diagrams | `docs/diagrams/linq-to-mongodb-sequence-translate-query.md`, `linq-to-mongodb-sequence-plan-query.md`, `linq-to-mongodb-sequence-execute-*.md` | Confirmed all transitions and error paths |

---

## State Machine

```mermaid
stateDiagram-v2
    [*] --> Building : MongoQueryableExtensions creates QueryIR shell

    Building --> Building : WithFilter / WithProjection / WithSort\nWithPagination / WithGroup / WithTerminal\n[IsImmutable = false — mutations accepted]

    Building --> Immutable : LinqExpressionVisitor.Visit completes\n[seal — IsImmutable = true]

    Building --> Faulted : LinqTranslationException\n[depth > MaxExpressionDepth=64\nor unsupported expression node]
    Building --> Faulted : NotSupportedLinqOperatorException\n[operator not in v1 set — e.g. Join]
    Building --> Faulted : OperationCanceledException\n[TranslationTimeoutMs=500ms exceeded\nor consumer ct cancelled]

    note right of Building
        With* methods accepted (IsImmutable=false).
        MeasureDepth pre-check guards StackOverflow.
        LinkedCancellationTokenSource(ct, 500ms) active.
    end note

    Immutable --> Planned : QueryPlanner.Plan completes\n[rewrite rules applied, ExecutionStrategy selected\nrewritten QueryIR is a new Immutable instance]

    Immutable --> Faulted : LinqTranslationException\n[rewrite rule produces invalid IR state\n— defensive invariant check]

    note right of Immutable
        IsImmutable = true.
        Any With* call throws InvalidOperationException.
        Ready for QueryPlanner input only.
    end note

    Planned --> Executing : executor.ExecuteAsync called\n[FindExecutor / AggregateExecutor / ScalarExecutor\ndispatches QueryPlan to MongoDB.Driver]

    note right of Planned
        QueryPlan holds reference to rewritten QueryIR.
        ExecutionStrategy is fixed: Find | Aggregate | Scalar.
        No further mutation possible.
    end note

    Executing --> Completed : cursor drained / scalar result returned\n[DiagnosticsPayload delivered to ILinqToMongoDbDiagnostics]

    Executing --> Faulted : MongoConnectionException\n[transient — consumer Polly pipeline retries]
    Executing --> Faulted : MongoCommandException\n[IsTransient=true → consumer retries\nIsTransient=false → non-retryable query error]
    Executing --> Faulted : OperationCanceledException\n[consumer ct cancelled or timeout fired]
    Executing --> Faulted : InvalidOperationException\n[Single/SingleOrDefault: 0 or 2+ results]

    note right of Executing
        CancellationToken forwarded to driver.
        No library-internal retry — consumer owns Polly pipeline.
        Activity span linq_to_mongodb.execute is active.
    end note

    Completed --> [*]
    Faulted --> [*]

    note right of Completed
        All exceptions = null.
        ExecutionElapsedTicks recorded.
        Object eligible for GC.
    end note

    note right of Faulted
        Terminal state — no recovery.
        Exception propagated to consumer unchanged.
        Activity span StopActivity(Status=Error) recorded.
    end note
```

---

## State Reference

| State | Business meaning | Entry condition | Valid operations | Exit transitions |
|---|---|---|---|---|
| `Building` | QueryIR shell is being populated node-by-node by `LinqExpressionVisitor` | `MongoQueryableExtensions` creates a new QueryIR instance | `WithFilter`, `WithProjection`, `WithSort`, `WithPagination`, `WithGroup`, `WithTerminal` | → Immutable (visitor completes), → Faulted (exception) |
| `Immutable` | Visitor has returned; IR is sealed and structurally valid; ready for planning | `LinqExpressionVisitor.Visit` returns successfully; `IsImmutable = true` set | Read-only access to all fields; any `With*` call throws `InvalidOperationException` | → Planned (planner completes), → Faulted (rewrite rule error) |
| `Planned` | `QueryPlanner.Plan` has produced a `QueryPlan` wrapping a new rewritten `QueryIR` | `QueryPlanner.Plan` returns; `ExecutionStrategy` fixed | Read-only; `QueryPlan` passed to executor | → Executing (executor called) |
| `Executing` | Appropriate executor is dispatching the `QueryPlan` to the MongoDB driver | `executor.ExecuteAsync` called | None — IR is consumed by executor; driver call in flight | → Completed (success), → Faulted (driver error / cancellation) |
| `Completed` | Driver returned results; cursor drained; diagnostics delivered | Driver call returns; cursor fully drained | None — terminal | → `[*]` |
| `Faulted` | An unrecoverable exception occurred at any lifecycle phase | Exception thrown during Building, Immutable→Planned, or Executing | None — terminal | → `[*]` |

---

## Transition Reference

| From | To | Trigger | Guard | Side effect |
|---|---|---|---|---|
| `[*]` | `Building` | `MongoQueryableExtensions` creates QueryIR shell | Consumer called terminal async method | `LinkedCancellationTokenSource(ct, 500ms)` created |
| `Building` | `Building` | `WithFilter` / `WithProjection` / `WithSort` / `WithPagination` / `WithGroup` / `WithTerminal` | `IsImmutable = false` | Returns new `QueryIR` instance (immutability model) |
| `Building` | `Immutable` | `LinqExpressionVisitor.Visit` completes | Expression depth ≤ 64; all nodes supported; timeout not exceeded | `IsImmutable = true`; linked `CancellationTokenSource` disposed |
| `Building` | `Faulted` | `LinqTranslationException` (depth exceeded) | `MeasureDepth(expression) > MaxExpressionDepth=64` | Exception propagated; `StopActivity(Status=Error)` |
| `Building` | `Faulted` | `LinqTranslationException` (unsupported node) | Visitor encounters node not in v1 supported set | Exception propagated unchanged to consumer |
| `Building` | `Faulted` | `NotSupportedLinqOperatorException` | Visitor detects structural operator not in v1 set (e.g. Join) | Exception propagated; `PlannedVersion` field set |
| `Building` | `Faulted` | `OperationCanceledException` | `TranslationTimeoutMs=500ms` exceeded or consumer ct cancelled during traversal | Linked token fires; exception propagated |
| `Immutable` | `Planned` | `QueryPlanner.Plan` completes | All rewrite rules produce structurally valid IR | New rewritten `QueryIR` (Immutable) wrapped in `QueryPlan`; `ExecutionStrategy` fixed |
| `Immutable` | `Faulted` | `LinqTranslationException` (invalid IR after rewrite) | Defensive post-rewrite invariant check fails | Exception propagated; indicates library bug |
| `Planned` | `Executing` | `executor.ExecuteAsync` called | `QueryPlan.Strategy` resolved to `Find` / `Aggregate` / `Scalar` | OTel `StartActivity("linq_to_mongodb.execute")` |
| `Executing` | `Completed` | Cursor drained / scalar result returned | No exception | `StopActivity(Status=Ok)`; `OnQueryExecuted` diagnostics callback |
| `Executing` | `Faulted` | `MongoConnectionException` | Driver connection failure (transient) | `StopActivity(Status=Error)`; `OnQueryExecuted(exception)` |
| `Executing` | `Faulted` | `MongoCommandException` | `IsTransient=true` or `IsTransient=false` | `StopActivity(Status=Error)`; `IsTransient=false` — do NOT retry |
| `Executing` | `Faulted` | `OperationCanceledException` | Consumer ct cancelled or timeout fired | `StopActivity(Status=Error)` |
| `Executing` | `Faulted` | `InvalidOperationException` | `Single`/`SingleOrDefault` terminal — 0 or 2+ results | Exception propagated; no diagnostics callback for domain violations |

---

## Invariants

- **`IsImmutable` is a one-way latch.** Once set to `true` (Building → Immutable), it can never revert. Any `With*` method call in Immutable/Planned/Executing/Completed/Faulted states throws `InvalidOperationException`.
- **Building state accepts only `With*` methods.** No executor, planner, or driver call is valid against a `Building` QueryIR.
- **Planned QueryIR is always a rewritten copy.** `QueryPlanner.Plan` never mutates the input `QueryIR` — it returns a new `QueryIR` inside a `QueryPlan`. Both the input and output IRs are in Immutable state.
- **Single/SingleOrDefault always enter Executing with Limit=2.** `QueryPlanner` injects an implicit `PaginationNode { Limit=2, Skip=0 }` before the Planned → Executing transition for these terminals. This invariant is enforced in the domain layer.
- **Faulted is terminal — no retry at IR level.** Consumer Polly pipeline may re-invoke the full lifecycle (new `QueryIR`) on retryable errors. The faulted instance is never reused.
- **Completed is terminal.** A completed `QueryIR` holds no mutable state and is eligible for GC immediately after the consumer receives its result.
- **`MaxExpressionDepth=64` check is pre-traversal.** Depth guard fires before `LinqExpressionVisitor` begins — prevents `StackOverflowException` during Building state.
- **TranslationTimeoutMs=500ms is active only during Building.** The linked `CancellationTokenSource` is created on entry to Building and disposed on exit (either Immutable or Faulted).

---

## Notes

- **Related sequence diagrams:**
  - [linq-to-mongodb-sequence-translate-query.md](linq-to-mongodb-sequence-translate-query.md) — Building → Immutable (happy path + all fault paths)
  - [linq-to-mongodb-sequence-plan-query.md](linq-to-mongodb-sequence-plan-query.md) — Immutable → Planned (Find / Aggregate / Scalar strategies)
  - [linq-to-mongodb-sequence-execute-find.md](linq-to-mongodb-sequence-execute-find.md) — Planned → Executing → Completed/Faulted (Find path)
  - [linq-to-mongodb-sequence-execute-aggregate.md](linq-to-mongodb-sequence-execute-aggregate.md) — Planned → Executing → Completed/Faulted (Aggregate path)
  - [linq-to-mongodb-sequence-execute-scalar.md](linq-to-mongodb-sequence-execute-scalar.md) — Planned → Executing → Completed/Faulted (Scalar path)
- **No consumed external events.** QueryIR lifecycle is entirely in-process — no message broker triggers.
- **Compensating actions.** There are none. QueryIR is read-only after sealing. Retry is the consumer's responsibility via Polly, which constructs a fresh QueryIR for each attempt.
- **OTel spans.** Two Activity spans bracket the lifecycle: `linq_to_mongodb.translate` (Building → Immutable) and `linq_to_mongodb.execute` (Executing → Completed/Faulted).
