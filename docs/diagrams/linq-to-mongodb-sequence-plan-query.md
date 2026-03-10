# Sequence Diagram — LinqToMongoDB: PlanQuery

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Use case:** PlanQuery — apply rewrite rules to a QueryIR and select the optimal ExecutionStrategy
**Trigger:** Internal — called immediately after TranslateQuery produces an immutable QueryIR
**Class diagram:** `docs/diagrams/linq-to-mongodb-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | `QueryPlanner`, `IRewriteRule`, `MatchHoistingRule`, `ProjectCollapsingRule`, `LimitSkipOrderRule`, `QueryPlan`, `ExecutionStrategy` enum |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | PlanQuery use case, rewrite rule order, strategy selection logic, Single/SingleOrDefault Limit(2) invariant |
| API spec | `docs/api/linq-to-mongodb-api.md` | `ExecutionStrategy` enum values (Find, Aggregate, Scalar), `QueryPlan<T>` record fields |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | No I/O in this phase — no timeout budgets apply |
| Event spec | N/A | — |

---

## Happy Path — Strategy: Find

```mermaid
sequenceDiagram
    autonumber
    participant Ext as MongoQueryableExtensions
    participant Planner as QueryPlanner
    participant R1 as MatchHoistingRule
    participant R2 as ProjectCollapsingRule
    participant R3 as LimitSkipOrderRule
    participant Plan as QueryPlan

    note over Ext: QueryIR arrives from TranslateQuery (immutable).<br/>Example: Where + OrderBy + Take — no GroupBy, no scalar terminal.

    Ext->>Planner: Plan(ir, options)
    activate Planner

    %% ── Rewrite Rule 1: MatchHoistingRule ──
    Planner->>R1: Apply(ir)
    activate R1
    note over R1: Moves FilterNode stages before SortNode and ProjectionNode.<br/>Produces a new immutable QueryIR — original is not mutated.
    R1-->>Planner: QueryIR (filter hoisted)
    deactivate R1

    %% ── Rewrite Rule 2: ProjectCollapsingRule ──
    Planner->>R2: Apply(ir)
    activate R2
    note over R2: Merges consecutive ProjectionNodes into a single $project stage.<br/>No-op if ≤1 ProjectionNode present.
    R2-->>Planner: QueryIR (projections collapsed)
    deactivate R2

    %% ── Rewrite Rule 3: LimitSkipOrderRule ──
    Planner->>R3: Apply(ir)
    activate R3
    note over R3: Ensures PaginationNode.Skip precedes PaginationNode.Limit in pipeline order.<br/>No-op if only one of Skip/Limit is present.
    R3-->>Planner: QueryIR (skip/limit ordered)
    deactivate R3

    %% ── Strategy Selection ──
    Planner->>Planner: SelectStrategy(rewrittenIr)
    note over Planner: Decision tree (in order):<br/>1. ir.Group != null → Aggregate<br/>2. terminal ∈ {Count, LongCount, Any, First, FirstOrDefault,<br/>   Single, SingleOrDefault, Distinct} → Scalar<br/>3. else → Find

    Planner->>Planner: strategy = ExecutionStrategy.Find
    note over Planner: Where + OrderBy + Take with no Group and ToList terminal → Find path.

    Planner->>Plan: new QueryPlan(rewrittenIr, Find, translationElapsedTicks)
    activate Plan
    Plan-->>Planner: QueryPlan
    deactivate Plan

    Planner-->>Ext: QueryPlan { Strategy=Find, RewrittenIr, TranslationElapsedTicks }
    deactivate Planner
```

---

## Happy Path — Strategy: Aggregate (GroupBy present)

```mermaid
sequenceDiagram
    autonumber
    participant Ext as MongoQueryableExtensions
    participant Planner as QueryPlanner
    participant R1 as MatchHoistingRule
    participant R2 as ProjectCollapsingRule
    participant R3 as LimitSkipOrderRule
    participant Plan as QueryPlan

    note over Ext: QueryIR has GroupNode (e.g. GroupBy + Select with Count/Sum).

    Ext->>Planner: Plan(ir, options)
    activate Planner

    Planner->>R1: Apply(ir)
    R1-->>Planner: QueryIR (filter hoisted before $group)

    Planner->>R2: Apply(ir)
    R2-->>Planner: QueryIR (projections collapsed)

    Planner->>R3: Apply(ir)
    R3-->>Planner: QueryIR (no-op — skip/limit not present in grouped query)

    Planner->>Planner: SelectStrategy(rewrittenIr)
    Planner->>Planner: ir.Group != null → strategy = ExecutionStrategy.Aggregate

    Planner->>Plan: new QueryPlan(rewrittenIr, Aggregate, translationElapsedTicks)
    Plan-->>Planner: QueryPlan
    Planner-->>Ext: QueryPlan { Strategy=Aggregate, RewrittenIr, TranslationElapsedTicks }
    deactivate Planner
```

---

## Happy Path — Strategy: Scalar (Count / Any / First / Single)

```mermaid
sequenceDiagram
    autonumber
    participant Ext as MongoQueryableExtensions
    participant Planner as QueryPlanner
    participant R1 as MatchHoistingRule
    participant R2 as ProjectCollapsingRule
    participant R3 as LimitSkipOrderRule
    participant Plan as QueryPlan

    note over Ext: Terminal is CountAsync, AnyAsync, FirstOrDefaultAsync, SingleAsync, etc.

    Ext->>Planner: Plan(ir, options)
    activate Planner

    Planner->>R1: Apply(ir)
    R1-->>Planner: QueryIR (filter hoisted)

    Planner->>R2: Apply(ir)
    R2-->>Planner: QueryIR (projections collapsed — often no-op for scalar queries)

    Planner->>R3: Apply(ir)
    R3-->>Planner: QueryIR

    Planner->>Planner: SelectStrategy(rewrittenIr)
    Planner->>Planner: terminal ∈ {Count, LongCount, Any, First, FirstOrDefault,<br/>Single, SingleOrDefault, Distinct} → strategy = ExecutionStrategy.Scalar

    alt terminal == Single OR terminal == SingleOrDefault
        Planner->>Planner: inject implicit PaginationNode { Limit=2, Skip=0 }
        note over Planner: Limit(2) allows ScalarExecutor to detect >1 result<br/>without a full collection scan. Domain invariant from service spec §2.
    end

    Planner->>Plan: new QueryPlan(rewrittenIr, Scalar, translationElapsedTicks)
    Plan-->>Planner: QueryPlan
    Planner-->>Ext: QueryPlan { Strategy=Scalar, RewrittenIr, TranslationElapsedTicks }
    deactivate Planner
```

---

## Error Path — Invalid IR state after rewrite (defensive)

```mermaid
sequenceDiagram
    autonumber
    participant Ext as MongoQueryableExtensions
    participant Planner as QueryPlanner
    participant R1 as MatchHoistingRule

    note over Planner: This path should never occur in correct operation.<br/>It is a defensive invariant check after each rewrite rule.

    Ext->>Planner: Plan(ir, options)
    activate Planner
    Planner->>R1: Apply(ir)
    R1-->>Planner: QueryIR (structurally invalid — e.g. null Filter with InNode referencing null Field)
    Planner->>Planner: ValidateIR(rewrittenIr) → invariant violated
    Planner-->>Ext: throw LinqTranslationException { ExpressionNodeType="InvalidIRStateAfterRewrite",<br/>Message="Internal: QueryIR invariant violated after MatchHoistingRule" }
    deactivate Planner
    note over Ext: This exception indicates a bug in the library, not a consumer error.<br/>Consumer should report as a GitHub issue.
```

---

## Strategy Selection Decision Tree

```mermaid
flowchart TD
    A[QueryIR enters QueryPlanner] --> B{ir.Group != null?}
    B -- Yes --> C[ExecutionStrategy.Aggregate]
    B -- No --> D{TerminalKind ∈ scalar set?}
    D -- Yes --> E[ExecutionStrategy.Scalar]
    E --> F{TerminalKind == Single\nor SingleOrDefault?}
    F -- Yes --> G[Inject implicit PaginationNode.Limit = 2]
    F -- No --> H[No implicit pagination]
    G --> I[Return QueryPlan]
    H --> I
    D -- No --> J[ExecutionStrategy.Find]
    J --> I
    C --> I
```

---

## Notes

- **No I/O:** PlanQuery is entirely in-process CPU work. No network calls, no MongoDB connection used. No timeout budget applies.
- **Rewrite rule order is invariant:** rules must always be applied in order `MatchHoistingRule → ProjectCollapsingRule → LimitSkipOrderRule`. Changing the order produces incorrect MongoDB pipeline stage ordering.
- **Immutability preserved:** each rewrite rule returns a **new** `QueryIR` instance — the input IR is never mutated. This is enforced by the domain layer (`IsImmutable = true`).
- **Single/SingleOrDefault implicit Limit(2):** injected here in the planner, not in the visitor. The domain invariant (from service spec §2) requires Limit(2) to allow the `ScalarExecutor` to detect multiple results and throw `InvalidOperationException` without scanning the full collection.
- **Next:** `QueryPlan` is passed to the appropriate executor based on `ExecutionStrategy` — see `linq-to-mongodb-sequence-execute-find.md`, `linq-to-mongodb-sequence-execute-aggregate.md`, or `linq-to-mongodb-sequence-execute-scalar.md`.
