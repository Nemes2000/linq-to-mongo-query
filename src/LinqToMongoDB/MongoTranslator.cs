using System.Linq.Expressions;
using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain.ValueObjects;
using LinqToMongoDB.Infrastructure.Builders;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LinqToMongoDB;

/// <summary>
/// Static escape hatch for translating LINQ expressions without executing them.
/// Use when you need only a FilterDefinition or PipelineDefinition for further composition.
/// </summary>
public static class MongoTranslator
{
    /// <summary>
    /// Translates a predicate expression into a FilterDefinition&lt;T&gt; without executing it.
    /// </summary>
    public static FilterDefinition<T> Filter<T>(
        Expression<Func<T, bool>> predicate,
        LinqToMongoDbOptions? options = null)
    {
        if (predicate is null) throw new ArgumentNullException(nameof(predicate));
        var opts = options ?? LinqToMongoDbOptions.Default;

        using var cts = new CancellationTokenSource(opts.TranslationTimeoutMs);
        var visitor = new LinqExpressionVisitor();
        var ir = visitor.Visit(predicate, opts, cts.Token);

        var builder = new MongoFilterBuilder<T>();
        return builder.Build(ir.Filter);
    }

    /// <summary>
    /// Translates an IQueryable&lt;TResult&gt; into a BsonDocument pipeline.
    /// </summary>
    public static List<BsonDocument> Pipeline<T, TResult>(
        IQueryable<TResult> queryable,
        LinqToMongoDbOptions? options = null)
    {
        if (queryable is null) throw new ArgumentNullException(nameof(queryable));
        var opts = options ?? LinqToMongoDbOptions.Default;

        using var cts = new CancellationTokenSource(opts.TranslationTimeoutMs);
        var visitor = new LinqExpressionVisitor();
        var ir = visitor.Visit(queryable.Expression, opts, cts.Token);

        var planner = new QueryPlanner();
        var plan = planner.Plan(ir, opts);

        var stageBuilder = new PipelineStageBuilder<T>();
        return stageBuilder.Build(plan.RewrittenIr);
    }

    /// <summary>
    /// Returns the QueryPlan (translated IR + execution strategy) for the given queryable
    /// without executing it. Used for diagnostics and testing.
    /// </summary>
    public static QueryPlan Explain<T>(
        IQueryable<T> queryable,
        LinqToMongoDbOptions? options = null)
    {
        if (queryable is null) throw new ArgumentNullException(nameof(queryable));
        var opts = options ?? LinqToMongoDbOptions.Default;

        using var cts = new CancellationTokenSource(opts.TranslationTimeoutMs);
        var visitor = new LinqExpressionVisitor();
        var ir = visitor.Visit(queryable.Expression, opts, cts.Token);

        var planner = new QueryPlanner();
        return planner.Plan(ir, opts);
    }
}
