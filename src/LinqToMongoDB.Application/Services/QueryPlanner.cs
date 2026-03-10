using System.Diagnostics;
using LinqToMongoDB.Application.Rules;
using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Application.Services;

public sealed class QueryPlanner
{
    private static readonly HashSet<TerminalKind> _scalarTerminals = new HashSet<TerminalKind>
    {
        TerminalKind.First,
        TerminalKind.FirstOrDefault,
        TerminalKind.Single,
        TerminalKind.SingleOrDefault,
        TerminalKind.Count,
        TerminalKind.LongCount,
        TerminalKind.Any,
        TerminalKind.Distinct
    };

    private readonly IReadOnlyList<IRewriteRule> _rules;

    public QueryPlanner()
    {
        _rules = new IRewriteRule[]
        {
            new MatchHoistingRule(),
            new ProjectCollapsingRule(),
            new LimitSkipOrderRule()
        };
    }

    public QueryPlan Plan(QueryIR ir, LinqToMongoDbOptions options)
    {
        if (ir is null) throw new ArgumentNullException(nameof(ir));
        if (options is null) throw new ArgumentNullException(nameof(options));

        var sw = Stopwatch.GetTimestamp();
        var rewrittenIr = ApplyRewriteRules(ir);
        var strategy = SelectStrategy(rewrittenIr);

        // Domain invariant: Single/SingleOrDefault require implicit Limit=2
        if (strategy == ExecutionStrategy.Scalar &&
            (rewrittenIr.Terminal == TerminalKind.Single || rewrittenIr.Terminal == TerminalKind.SingleOrDefault))
        {
            var implicitPagination = new PaginationNode(limit: 2, skip: 0);
            // Create a new sealed IR with the pagination injected
            var irWithLimit = new QueryIR(
                rewrittenIr.Filter,
                rewrittenIr.Projection,
                rewrittenIr.Sorts,
                implicitPagination,
                rewrittenIr.Group,
                rewrittenIr.Terminal,
                isImmutable: true);
            rewrittenIr = irWithLimit;
        }

        long elapsedTicks = Stopwatch.GetTimestamp() - sw;
        return new QueryPlan(rewrittenIr, strategy, elapsedTicks);
    }

    private QueryIR ApplyRewriteRules(QueryIR ir)
    {
        var current = ir;
        foreach (var rule in _rules)
        {
            current = rule.Apply(current);
            if (current is null)
                throw new LinqTranslationException(
                    "InvalidIRStateAfterRewrite",
                    $"Internal: QueryIR invariant violated after {rule.GetType().Name}. This is a library bug — please report.");
        }
        return current;
    }

    private ExecutionStrategy SelectStrategy(QueryIR ir)
    {
        if (ir.Group is not null)
            return ExecutionStrategy.Aggregate;

        if (_scalarTerminals.Contains(ir.Terminal))
            return ExecutionStrategy.Scalar;

        return ExecutionStrategy.Find;
    }
}
