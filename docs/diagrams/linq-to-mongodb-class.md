# Class Diagram — LinqToMongoDB

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Bounded context:** Query Translation

---

## Specs Read

| Spec | File | Used for |
|---|---|---|
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | All entities, use cases, invariants, layer rules |
| API spec | `docs/api/linq-to-mongodb-api.md` | Public type signatures, method names, exception hierarchy |
| System spec | `docs/architecture/system-linq-to-mongodb.md` | Bounded context, dependency direction |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | Safety guard values (TranslationTimeoutMs, MaxExpressionDepth) |
| Event spec(s) | None — library publishes no domain events | — |

---

## Domain Model

```mermaid
classDiagram
    %% ─────────────────────────────────────────
    %% DOMAIN — LinqToMongoDB.Domain
    %% No external dependencies. BCL only.
    %% ─────────────────────────────────────────

    class QueryIR {
        <<AggregateRoot>>
        +FilterNode? Filter
        +ProjectionNode? Projection
        +List~SortNode~ Sorts
        +PaginationNode? Pagination
        +GroupNode? Group
        +TerminalKind Terminal
        +bool IsImmutable
        +QueryIR WithFilter(FilterNode filter) QueryIR
        +QueryIR WithProjection(ProjectionNode projection) QueryIR
        +QueryIR WithSort(SortNode sort) QueryIR
        +QueryIR WithPagination(PaginationNode pagination) QueryIR
        +QueryIR WithGroup(GroupNode group) QueryIR
        +QueryIR WithTerminal(TerminalKind terminal) QueryIR
    }

    class FilterNode {
        <<abstract>>
        +abstract string NodeType
    }

    class EqualNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class NotEqualNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class GreaterThanNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class LessThanNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class GreaterThanOrEqualNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class LessThanOrEqualNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class AndNode {
        +FilterNode Left
        +FilterNode Right
    }

    class OrNode {
        +FilterNode Left
        +FilterNode Right
    }

    class NotNode {
        +FilterNode Operand
    }

    class InNode {
        +FieldReference Field
        +List~ConstantValue~ Values
    }

    class ContainsNode {
        +FieldReference Field
        +ConstantValue Value
    }

    class RegexNode {
        +FieldReference Field
        +string Pattern
        +string Options
    }

    class ProjectionNode {
        +List~string~ IncludedFields
        +List~string~ ExcludedFields
        +List~ComputedField~ ComputedFields
    }

    class SortNode {
        +FieldReference Field
        +SortDirection Direction
    }

    class SortDirection {
        <<enumeration>>
        Ascending
        Descending
    }

    class PaginationNode {
        +int Limit
        +int Skip
    }

    class GroupNode {
        +FieldReference Key
        +List~AccumulatorNode~ Accumulators
        +bool HasSingleKey()
    }

    class AccumulatorNode {
        +AccumulatorKind Kind
        +FieldReference? Field
    }

    class AccumulatorKind {
        <<enumeration>>
        Count
        Sum
        Min
        Max
        Average
    }

    class TerminalKind {
        <<enumeration>>
        ToList
        First
        FirstOrDefault
        Single
        SingleOrDefault
        Count
        LongCount
        Any
        Distinct
    }

    class FieldReference {
        <<ValueObject>>
        +string Path
        +int Depth
        +bool IsValid()
        +string ToString()
    }

    class ConstantValue {
        <<ValueObject>>
        +object? RawValue
        +Type ValueType
        +string ToString()
        %% ToString() returns "<redacted>" unless IncludeValuesInDiagnostics=true
        %% PII risk: may contain consumer predicate literals — never log raw value
    }

    class LinqToMongoDbOptions {
        <<ValueObject>>
        +int TranslationTimeoutMs = 500
        +int MaxExpressionDepth = 64
        +bool IncludeValuesInDiagnostics = false
        +ILinqToMongoDbDiagnostics? DiagnosticsSink
        +LinqToMongoDbOptions Default$
    }

    class LinqTranslationException {
        +string ExpressionNodeType
        +string Message
    }

    class NotSupportedLinqOperatorException {
        +string OperatorName
        +string PlannedVersion
    }

    %% ─────────────────────────────────────────
    %% APPLICATION — LinqToMongoDB.Application
    %% Depends on Domain only.
    %% ─────────────────────────────────────────

    class LinqExpressionVisitor {
        +QueryIR Visit(Expression expression, LinqToMongoDbOptions options)
        -FilterNode VisitBinary(BinaryExpression node)
        -FilterNode VisitMethodCall(MethodCallExpression node)
        -FieldReference VisitMember(Expression node)
        -ConstantValue VisitConstant(Expression node)
        -int MeasureDepth(Expression expression)
        %% VisitMember: unwraps Convert(MemberExpression) for implicit type-cast edges
        %% VisitConstant: evaluates Convert(Constant(...)) to widen int→decimal/long/double etc.
    }

    class IRewriteRule {
        <<interface>>
        +QueryIR Apply(QueryIR ir) QueryIR
    }

    class MatchHoistingRule {
        +QueryIR Apply(QueryIR ir) QueryIR
        %% Moves FilterNode before $sort and $project stages
    }

    class ProjectCollapsingRule {
        +QueryIR Apply(QueryIR ir) QueryIR
        %% Merges consecutive ProjectionNodes into one $project
    }

    class LimitSkipOrderRule {
        +QueryIR Apply(QueryIR ir) QueryIR
        %% Enforces $skip before $limit when both present
    }

    class QueryPlan {
        +QueryIR RewrittenIr
        +ExecutionStrategy Strategy
        +long TranslationElapsedTicks
    }

    class ExecutionStrategy {
        <<enumeration>>
        Find
        Aggregate
        Scalar
    }

    class QueryPlanner {
        +QueryPlan Plan(QueryIR ir, LinqToMongoDbOptions options)
        -ExecutionStrategy SelectStrategy(QueryIR ir)
        -QueryIR ApplyRewriteRules(QueryIR ir)
    }

    class DiagnosticsPayload {
        <<ValueObject>>
        +string ExpressionSummary
        +string TranslatedQueryJson
        +ExecutionStrategy Strategy
        +long TranslationElapsedTicks
        +long ExecutionElapsedTicks
        +DateTimeOffset Timestamp
    }

    %% ─────────────────────────────────────────
    %% INFRASTRUCTURE — LinqToMongoDB.Infrastructure
    %% Owns MongoDB.Driver references.
    %% ─────────────────────────────────────────

    class IQueryExecutor~T~ {
        <<interface>>
        +Task ExecuteAsync(QueryPlan plan, IMongoCollection~T~ collection, CancellationToken ct)
    }

    class FindExecutor~T~ {
        +Task~IAsyncCursor~T~~ ExecuteAsync(QueryPlan plan, IMongoCollection~T~ collection, CancellationToken ct)
        -FilterDefinition~T~ BuildFilter(FilterNode node)
        -SortDefinition~T~ BuildSort(List~SortNode~ sorts)
    }

    class AggregateExecutor~TDocument, TResult~ {
        +Task~IAsyncCursor~TResult~~ ExecuteAsync(QueryPlan plan, IMongoCollection~TDocument~ collection, CancellationToken ct)
        -PipelineDefinition~TDocument, TResult~ BuildPipeline(QueryIR ir)
    }

    class ScalarExecutor~T~ {
        +Task ExecuteAsync(QueryPlan plan, IMongoCollection~T~ collection, CancellationToken ct)
        %% Dispatches to CountDocumentsAsync / Find().Limit(1) / DistinctAsync
    }

    class FilterDefinitionBuilder~T~ {
        +FilterDefinition~T~ Build(FilterNode node)
        -FilterDefinition~T~ BuildEqual(EqualNode node)
        -FilterDefinition~T~ BuildComposite(AndNode node)
        -FilterDefinition~T~ BuildIn(InNode node)
        -FilterDefinition~T~ BuildRegex(RegexNode node)
    }

    class SortDefinitionBuilder~T~ {
        +SortDefinition~T~ Build(List~SortNode~ sorts)
    }

    class PipelineStageBuilder~T~ {
        +List~PipelineStageDefinition~ Build(QueryIR ir)
        -PipelineStageDefinition BuildMatchStage(FilterNode filter)
        -PipelineStageDefinition BuildGroupStage(GroupNode group)
        -PipelineStageDefinition BuildProjectStage(ProjectionNode projection)
        -PipelineStageDefinition BuildSortStage(List~SortNode~ sorts)
        -PipelineStageDefinition BuildLimitStage(int limit)
        -PipelineStageDefinition BuildSkipStage(int skip)
    }

    %% ─────────────────────────────────────────
    %% FACADE — LinqToMongoDB (public NuGet surface)
    %% Composition root. Depends on Application + Infrastructure.
    %% ─────────────────────────────────────────

    class MongoQueryable~T~ {
        -IMongoCollection~T~ _collection
        -LinqToMongoDbOptions _options
        -Expression _expression
        +IQueryProvider Provider
        +Expression Expression
        +Type ElementType
        +IEnumerator~T~ GetEnumerator()
        %% GetEnumerator() throws InvalidOperationException — no sync materialisation (ADR 0006)
        %% Implements IOrderedQueryable~T~ so Queryable.OrderBy/ThenBy cast succeeds (ADR 0002)
    }

    class MongoCollectionExtensions {
        <<static>>
        +IQueryable~T~ AsLinqQueryable~T~(IMongoCollection~T~ collection, LinqToMongoDbOptions? options)$
    }

    class MongoQueryableExtensions {
        <<static>>
        +Task~List~T~~ ToListAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~T?~ FirstOrDefaultAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~T~ FirstAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~T?~ SingleOrDefaultAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~T~ SingleAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~long~ CountAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~long~ LongCountAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task~bool~ AnyAsync~T~(IQueryable~T~ source, CancellationToken ct)$
        +Task ForEachAsync~T~(IQueryable~T~ source, Func~T, Task~ action, CancellationToken ct)$
        +IAsyncEnumerable~T~ AsAsyncEnumerable~T~(IQueryable~T~ source, CancellationToken ct)$
    }

    class MongoTranslator {
        <<static>>
        +FilterDefinition~T~ Filter~T~(Expression~Func~T,bool~~ predicate, LinqToMongoDbOptions? options)$
        +PipelineDefinition~T, TResult~ Pipeline~T, TResult~(IQueryable~TResult~ queryable, LinqToMongoDbOptions? options)$
        +QueryPlan~T~ Explain~T~(IQueryable~T~ queryable, LinqToMongoDbOptions? options)$
    }

    class ILinqToMongoDbDiagnostics {
        <<interface>>
        +void OnQueryTranslated(DiagnosticsPayload payload)
        +void OnQueryExecuted(DiagnosticsPayload payload, Exception? executionException)
    }

    %% ─────────────────────────────────────────
    %% RELATIONSHIPS
    %% ─────────────────────────────────────────

    %% Domain — QueryIR aggregate
    QueryIR *-- "0..1" FilterNode : Filter
    QueryIR *-- "0..1" ProjectionNode : Projection
    QueryIR *-- "0..*" SortNode : Sorts
    QueryIR *-- "0..1" PaginationNode : Pagination
    QueryIR *-- "0..1" GroupNode : Group
    QueryIR --> TerminalKind : Terminal

    %% FilterNode hierarchy
    FilterNode <|-- EqualNode
    FilterNode <|-- NotEqualNode
    FilterNode <|-- GreaterThanNode
    FilterNode <|-- LessThanNode
    FilterNode <|-- GreaterThanOrEqualNode
    FilterNode <|-- LessThanOrEqualNode
    FilterNode <|-- AndNode
    FilterNode <|-- OrNode
    FilterNode <|-- NotNode
    FilterNode <|-- InNode
    FilterNode <|-- ContainsNode
    FilterNode <|-- RegexNode

    %% Leaf filter nodes reference value objects
    EqualNode --> FieldReference : Field
    EqualNode --> ConstantValue : Value
    NotEqualNode --> FieldReference : Field
    NotEqualNode --> ConstantValue : Value
    GreaterThanNode --> FieldReference : Field
    GreaterThanNode --> ConstantValue : Value
    LessThanNode --> FieldReference : Field
    LessThanNode --> ConstantValue : Value
    GreaterThanOrEqualNode --> FieldReference : Field
    GreaterThanOrEqualNode --> ConstantValue : Value
    LessThanOrEqualNode --> FieldReference : Field
    LessThanOrEqualNode --> ConstantValue : Value
    InNode --> FieldReference : Field
    InNode *-- "1..*" ConstantValue : Values
    ContainsNode --> FieldReference : Field
    ContainsNode --> ConstantValue : Value
    RegexNode --> FieldReference : Field

    %% Composite filter nodes
    AndNode *-- FilterNode : Left
    AndNode *-- FilterNode : Right
    OrNode *-- FilterNode : Left
    OrNode *-- FilterNode : Right
    NotNode *-- FilterNode : Operand

    %% Projection, Sort, Group value objects
    SortNode --> FieldReference : Field
    SortNode --> SortDirection : Direction
    GroupNode --> FieldReference : Key
    GroupNode *-- "1..*" AccumulatorNode : Accumulators
    AccumulatorNode --> AccumulatorKind : Kind
    AccumulatorNode --> FieldReference : Field

    %% Exception hierarchy
    LinqTranslationException <|-- NotSupportedLinqOperatorException

    %% Application — visitor produces QueryIR
    LinqExpressionVisitor ..> QueryIR : produces
    LinqExpressionVisitor ..> FilterNode : builds
    LinqExpressionVisitor ..> FieldReference : resolves
    LinqExpressionVisitor ..> ConstantValue : extracts
    LinqExpressionVisitor ..> LinqTranslationException : throws

    %% Application — rewrite rules
    IRewriteRule <|.. MatchHoistingRule
    IRewriteRule <|.. ProjectCollapsingRule
    IRewriteRule <|.. LimitSkipOrderRule

    %% Application — planner
    QueryPlanner ..> QueryIR : reads
    QueryPlanner ..> IRewriteRule : applies
    QueryPlanner ..> QueryPlan : produces
    QueryPlan --> QueryIR : RewrittenIr
    QueryPlan --> ExecutionStrategy : Strategy

    %% Infrastructure — executors
    IQueryExecutor~T~ <|.. FindExecutor~T~
    IQueryExecutor~T~ <|.. ScalarExecutor~T~

    FindExecutor~T~ ..> QueryPlan : reads
    FindExecutor~T~ --> FilterDefinitionBuilder~T~ : uses
    FindExecutor~T~ --> SortDefinitionBuilder~T~ : uses

    AggregateExecutor~TDocument, TResult~ ..> QueryPlan : reads
    AggregateExecutor~TDocument, TResult~ --> PipelineStageBuilder~T~ : uses

    ScalarExecutor~T~ ..> QueryPlan : reads

    FilterDefinitionBuilder~T~ ..> FilterNode : maps
    SortDefinitionBuilder~T~ ..> SortNode : maps
    PipelineStageBuilder~T~ ..> QueryIR : maps

    %% Facade — composition
    MongoCollectionExtensions ..> MongoQueryable~T~ : creates
    MongoQueryable~T~ ..> LinqExpressionVisitor : invokes via Application
    MongoQueryable~T~ ..> QueryPlanner : invokes via Application
    MongoQueryable~T~ --> LinqToMongoDbOptions : configured by

    MongoQueryableExtensions ..> MongoQueryable~T~ : extends
    MongoQueryableExtensions ..> FindExecutor~T~ : dispatches to
    MongoQueryableExtensions ..> AggregateExecutor~TDocument, TResult~ : dispatches to
    MongoQueryableExtensions ..> ScalarExecutor~T~ : dispatches to

    MongoTranslator ..> LinqExpressionVisitor : invokes
    MongoTranslator ..> QueryPlanner : invokes
    MongoTranslator ..> QueryPlan : returns

    LinqToMongoDbOptions --> ILinqToMongoDbDiagnostics : DiagnosticsSink
    ILinqToMongoDbDiagnostics ..> DiagnosticsPayload : receives

    QueryPlanner ..> DiagnosticsPayload : builds via BuildDiagnosticsPayload
```

---

## Relationship Key

| Symbol | Meaning |
|---|---|
| `*--` | Composition (child owned, lifecycle-bound to parent) |
| `o--` | Aggregation (referenced, independent lifecycle) |
| `-->` | Association (uses / holds reference) |
| `..>` | Dependency (produces / invokes / throws) |
| `<\|--` | Inheritance |
| `<\|..` | Interface implementation |

---

## Notes

### Aggregate invariants (enforced in domain layer)
- `QueryIR` is **immutable after construction** — all `With*` methods return a new `QueryIR` instance; no mutation.
- `FieldReference.Path` depth is validated against `LinqToMongoDbOptions.MaxExpressionDepth` (default: 64) before traversal begins. Violation throws `LinqTranslationException`.
- `ConstantValue.ToString()` returns `"<redacted>"` by default — raw values exposed only when `IncludeValuesInDiagnostics: true`.
- `GroupNode` must have exactly one `Key` in v1. Multiple keys throw `NotSupportedLinqOperatorException`.
- `TerminalKind.Single` and `TerminalKind.SingleOrDefault` imply an implicit `PaginationNode.Limit = 2` injected by the `QueryPlanner`.

### PII fields
- `ConstantValue.RawValue` — **potentially PII** (consumer predicate literals such as email addresses, names, IDs). Never logged, traced, or persisted by the library. Redacted in `ToString()` by default. Marked for awareness — callers must not propagate this value outside the translation pipeline.

### Integration events
- None. This library publishes no domain events and consumes none.

### Pending sequence diagrams (`/spec-sequence-diagram`)
- **TranslateQuery** — expression tree → LinqExpressionVisitor → QueryIR (with timeout guard)
- **PlanQuery** — QueryIR → rewrite rules → QueryPlan → ExecutionStrategy selection
- **Execute (Find path)** — MongoQueryable → FindExecutor → IMongoCollection.FindAsync
- **Execute (Aggregate path)** — MongoQueryable → AggregateExecutor → IMongoCollection.AggregateAsync
- **Execute (Scalar path)** — MongoQueryable → ScalarExecutor → CountDocumentsAsync / Find.Limit(1)

### Pending state diagrams (`/spec-state-diagram`)
- `QueryIR` has a construction-time immutability state transition: **Building → Immutable** (sealed after `LinqExpressionVisitor` completes). Worth diagramming as it enforces a key domain invariant.
