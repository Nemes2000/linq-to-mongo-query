using LinqToMongoDB.Domain;

namespace LinqToMongoDB.Application.Services;

public sealed class QueryPlan
{
    public QueryIR RewrittenIr { get; }
    public ExecutionStrategy Strategy { get; }
    public long TranslationElapsedTicks { get; }

    public QueryPlan(QueryIR rewrittenIr, ExecutionStrategy strategy, long translationElapsedTicks)
    {
        RewrittenIr = rewrittenIr ?? throw new ArgumentNullException(nameof(rewrittenIr));
        Strategy = strategy;
        TranslationElapsedTicks = translationElapsedTicks;
    }
}
