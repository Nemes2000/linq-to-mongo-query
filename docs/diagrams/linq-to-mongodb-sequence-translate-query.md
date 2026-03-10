# Sequence Diagram — LinqToMongoDB: TranslateQuery

**Status:** Draft
**Date:** 2026-03-08
**Service:** linq-to-mongodb
**Use case:** TranslateQuery — convert an accumulated LINQ expression tree into an immutable QueryIR
**Trigger:** Consumer calls a terminal async method (e.g. `ToListAsync(ct)`) on an `IQueryable<T>` returned by `AsLinqQueryable()`
**Class diagram:** `docs/diagrams/linq-to-mongodb-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/linq-to-mongodb-class.md` | `LinqExpressionVisitor`, `QueryIR`, `FilterNode` hierarchy, `FieldReference`, `ConstantValue`, method signatures |
| Service spec | `docs/architecture/service-linq-to-mongodb.md` | TranslateQuery use case steps, `MaxExpressionDepth=64`, `TranslationTimeoutMs=500ms` |
| API spec | `docs/api/linq-to-mongodb-api.md` | `LinqTranslationException`, `NotSupportedLinqOperatorException` signatures |
| Resilience spec | `docs/architecture/resilience-linq-to-mongodb.md` | `TranslationTimeoutMs=500ms` guard, `MaxExpressionDepth=64` guard |
| Event spec | N/A — no events | — |

---

## Happy Path

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant MQ as MongoQueryable~T~
    participant Visitor as LinqExpressionVisitor
    participant IR as QueryIR

    Consumer->>Ext: ToListAsync(IQueryable~T~ source, CancellationToken ct)
    activate Ext

    Ext->>Ext: create LinkedCancellationTokenSource(ct, TranslationTimeoutMs=500ms)
    note over Ext: Two-token link: consumer ct + 500ms translation timeout.<br/>Whichever fires first cancels the linked token.

    Ext->>MQ: ExtractExpression() → Expression
    activate MQ
    MQ-->>Ext: expression (accumulated LINQ tree)
    deactivate MQ

    Ext->>Ext: MeasureDepth(expression)
    note over Ext: Pre-traversal depth check — O(n) walk, no recursion.<br/>Guards against StackOverflowException before visitor begins.

    alt depth > MaxExpressionDepth (64)
        Ext-->>Consumer: throw LinqTranslationException("ExpressionDepthExceeded")
    end

    Ext->>Visitor: Visit(expression, options, linkedCancellationToken)
    activate Visitor

    loop For each node in expression tree (depth-first)
        alt BinaryExpression (==, !=, >, <, >=, <=, &&, ||)
            Visitor->>Visitor: VisitBinary(node) → EqualNode / AndNode / OrNode / ...
        else MethodCallExpression (Contains, StartsWith, EndsWith, string methods)
            Visitor->>Visitor: VisitMethodCall(node) → ContainsNode / RegexNode / InNode / ...
        else MemberExpression (x.Field, x.Address.City)
            Visitor->>Visitor: VisitMember(node) → FieldReference(Path="field.path")
        else ConstantExpression (literal values)
            Visitor->>Visitor: VisitConstant(node) → ConstantValue(RawValue, redacted by default)
        else UnaryExpression (!)
            Visitor->>Visitor: VisitUnary(node) → NotNode
        end
    end

    Visitor->>IR: new QueryIR(filter, projection, sorts, pagination, group, terminal)
    activate IR
    IR->>IR: seal() — mark IsImmutable = true
    IR-->>Visitor: QueryIR (immutable)
    deactivate IR

    Visitor-->>Ext: QueryIR
    deactivate Visitor

    Ext-->>Consumer: QueryIR (passed internally to QueryPlanner — see PlanQuery diagram)
    deactivate Ext
```

---

## Error Paths

### Expression depth exceeded (pre-traversal guard)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant MQ as MongoQueryable~T~

    Consumer->>Ext: ToListAsync(source, ct)
    Ext->>MQ: ExtractExpression()
    MQ-->>Ext: expression (depth=72, exceeds MaxExpressionDepth=64)
    Ext->>Ext: MeasureDepth(expression) → 72
    Ext-->>Consumer: throw LinqTranslationException { ExpressionNodeType="ExpressionDepthExceeded",<br/>Message="Expression depth 72 exceeds MaxExpressionDepth 64" }
    note over Consumer: Message never includes predicate values.<br/>Consumer should log ExpressionNodeType and depth only.
```

### Unsupported expression node (mid-traversal)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Visitor as LinqExpressionVisitor

    Consumer->>Ext: ToListAsync(source, ct)
    activate Ext
    Ext->>Visitor: Visit(expression, options, ct)
    activate Visitor
    Visitor->>Visitor: VisitMethodCall — node is arbitrary user method call (not in supported set)
    Visitor-->>Ext: throw LinqTranslationException { ExpressionNodeType="MethodCallExpression",<br/>Message="Method 'ToUpper' is not supported in LinqToMongoDB v1" }
    deactivate Visitor
    Ext-->>Consumer: LinqTranslationException propagated
    deactivate Ext
```

### Unsupported LINQ operator (structural — e.g. Join)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Visitor as LinqExpressionVisitor

    Consumer->>Ext: ToListAsync(source, ct)
    note over Consumer: source was built with .Join(...) — not in v1 operator set (ADR 0003)
    activate Ext
    Ext->>Visitor: Visit(expression, options, ct)
    activate Visitor
    Visitor->>Visitor: VisitMethodCall — detects "Join" MethodCallExpression
    Visitor-->>Ext: throw NotSupportedLinqOperatorException { OperatorName="Join",<br/>PlannedVersion="v2",<br/>Message="LINQ operator 'Join' is not supported in LinqToMongoDB v1. Planned for v2." }
    deactivate Visitor
    Ext-->>Consumer: NotSupportedLinqOperatorException propagated
    deactivate Ext
```

### Translation timeout (TranslationTimeoutMs=500ms exceeded)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Visitor as LinqExpressionVisitor

    Consumer->>Ext: ToListAsync(source, ct)
    activate Ext
    Ext->>Ext: LinkedCancellationTokenSource(ct, timeout=500ms)
    Ext->>Visitor: Visit(expression, options, linkedCt)
    activate Visitor
    note over Visitor: Traversal of pathologically large expression tree<br/>in progress — exceeds 500ms wall time
    Visitor->>Visitor: linkedCt.IsCancellationRequested → true (timeout fired)
    Visitor-->>Ext: throw OperationCanceledException(linkedCt.Token)
    deactivate Visitor
    note over Ext: Linked token cancelled by timeout, NOT by consumer ct.<br/>Consumer's original ct is still valid.
    Ext-->>Consumer: OperationCanceledException propagated
    deactivate Ext
    note over Consumer: Distinguish timeout from consumer cancellation by<br/>checking exception.CancellationToken ≠ consumer ct.
```

### Consumer cancellation (ct cancelled before translation completes)

```mermaid
sequenceDiagram
    autonumber
    participant Consumer
    participant Ext as MongoQueryableExtensions
    participant Visitor as LinqExpressionVisitor

    Consumer->>Ext: ToListAsync(source, ct)
    note over Consumer: Consumer cancels ct mid-translation<br/>(e.g. HTTP request aborted)
    activate Ext
    Ext->>Visitor: Visit(expression, options, linkedCt)
    activate Visitor
    Visitor->>Visitor: linkedCt.IsCancellationRequested → true (consumer ct fired)
    Visitor-->>Ext: throw OperationCanceledException(consumer ct)
    deactivate Visitor
    Ext-->>Consumer: OperationCanceledException propagated
    deactivate Ext
```

---

## Notes

- **Translation timeout:** `TranslationTimeoutMs = 500ms` (default, configurable via `LinqToMongoDbOptions`). The linked `CancellationTokenSource` merges the consumer token and the timeout — whichever fires first cancels traversal.
- **Depth guard:** `MaxExpressionDepth = 64` (default). Checked via a non-recursive O(n) pre-traversal depth scan — this itself is bounded and cannot overflow the stack.
- **PII safety:** `ConstantValue.ToString()` returns `"<redacted>"` in all exception messages unless `IncludeValuesInDiagnostics = true`. Predicate literals (e.g. email addresses, IDs) never appear in exception messages by default.
- **Immutability:** `QueryIR` is sealed immediately after the visitor returns — `IsImmutable = true`. Any attempt to mutate after sealing throws `InvalidOperationException` in the domain layer.
- **No I/O:** This entire flow is in-process CPU work. No network calls, no MongoDB connection used.
- **Next:** `QueryIR` is passed directly to `QueryPlanner` — see `linq-to-mongodb-sequence-plan-query.md`.
