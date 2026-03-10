using System.Diagnostics;
using System.Linq.Expressions;
using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain.ValueObjects;
using LinqToMongoDB.Infrastructure.Executors;
using MongoDB.Driver;

namespace LinqToMongoDB;

public static class MongoQueryableExtensions
{
    public static Task<List<T>> ToListAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.ToList, ct);
        return ExecuteWithDiagnosticsAsync(
            options,
            plan,
            async () =>
            {
                var executor = new FindExecutor<T>();
                return await executor.ExecuteAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "find",
            ct);
    }

    public static Task<T?> FirstOrDefaultAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.FirstOrDefault, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, T?>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteFirstOrDefaultAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "find", ct);
    }

    public static Task<T> FirstAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.First, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, T>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteFirstAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "find", ct);
    }

    public static Task<T?> SingleOrDefaultAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.SingleOrDefault, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, T?>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteSingleOrDefaultAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "find", ct);
    }

    public static Task<T> SingleAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.Single, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, T>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteSingleAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "find", ct);
    }

    public static Task<long> CountAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.Count, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, long>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteCountAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "count_documents", ct);
    }

    public static Task<long> LongCountAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default) =>
        CountAsync(source, ct);

    public static Task<bool> AnyAsync<T>(
        this IQueryable<T> source,
        CancellationToken ct = default)
    {
        var (collection, plan, options) = PrepareExecution<T>(source, TerminalKindHelper.Any, ct);
        return ExecuteScalarWithDiagnosticsAsync<T, bool>(
            options, plan,
            async () =>
            {
                var executor = new ScalarExecutor<T>();
                return await executor.ExecuteAnyAsync(plan, collection, ct).ConfigureAwait(false);
            },
            "count_documents", ct);
    }

    public static async Task ForEachAsync<T>(
        this IQueryable<T> source,
        Func<T, Task> action,
        CancellationToken ct = default)
    {
        if (action is null) throw new ArgumentNullException(nameof(action));
        var list = await source.ToListAsync(ct).ConfigureAwait(false);
        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            await action(item).ConfigureAwait(false);
        }
    }

    public static async IAsyncEnumerable<T> AsAsyncEnumerable<T>(
        this IQueryable<T> source,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        var list = await source.ToListAsync(ct).ConfigureAwait(false);
        foreach (var item in list)
        {
            ct.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    // ── Internal helpers ────────────────────────────────────────────────────

    private static (IMongoCollection<T> collection, QueryPlan plan, LinqToMongoDbOptions options)
        PrepareExecution<T>(IQueryable<T> source, Domain.Nodes.TerminalKind terminal, CancellationToken ct)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));

        var (collection, expression, options) = ResolveRoot<T>(source);

        using var timeoutCts = new CancellationTokenSource(options.TranslationTimeoutMs);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        var visitor = new LinqToMongoDB.Application.Services.LinqExpressionVisitor();
        var ir = visitor.Visit(expression, options, linkedCts.Token);

        var irWithTerminal = ir.IsImmutable
            ? new Domain.QueryIR(ir.Filter, ir.Projection, ir.Sorts, ir.Pagination, ir.Group, terminal, isImmutable: true)
            : ir.WithTerminal(terminal);

        if (!irWithTerminal.IsImmutable)
            irWithTerminal.Seal();

        var planner = new QueryPlanner();
        var plan = planner.Plan(irWithTerminal, options);

        return (collection, plan, options);
    }

    private static (IMongoCollection<T> collection, Expression expression, LinqToMongoDbOptions options)
        ResolveRoot<T>(IQueryable<T> source)
    {
        if (source is MongoQueryable<T> mq)
            return (mq.Collection, mq.Expression, mq.Options);

        // Walk the expression tree to find the root MongoQueryable<T>
        var root = FindRootMongoQueryable<T>(source.Expression);
        if (root is not null)
            return (root.Collection, source.Expression, root.Options);

        throw new InvalidOperationException(
            $"LinqToMongoDB terminal methods require the query to originate from IMongoCollection<T>.AsLinqQueryable(). Got: {source.GetType().Name}.");
    }

    private static MongoQueryable<T>? FindRootMongoQueryable<T>(Expression expression)
    {
        return expression switch
        {
            ConstantExpression { Value: MongoQueryable<T> mq } => mq,
            MethodCallExpression mce when mce.Arguments.Count > 0 =>
                FindRootMongoQueryable<T>(mce.Arguments[0]),
            _ => null
        };
    }

    private static async Task<List<T>> ExecuteWithDiagnosticsAsync<T>(
        LinqToMongoDbOptions options,
        QueryPlan plan,
        Func<Task<List<T>>> execute,
        string dbOperation,
        CancellationToken ct)
    {
        var sw = Stopwatch.GetTimestamp();
        using var activity = LinqToMongoDbActivitySource.Source.StartActivity("linq_to_mongodb.execute");
        activity?.SetTag("db.system", "mongodb");
        activity?.SetTag("db.operation", dbOperation);

        Exception? executionException = null;
        List<T> result;
        try
        {
            result = await execute().ConfigureAwait(false);
            activity?.SetStatus(ActivityStatusCode.Ok);
        }
        catch (Exception ex)
        {
            executionException = ex;
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
        finally
        {
            long executionTicks = Stopwatch.GetTimestamp() - sw;
            if (options.DiagnosticsSink is not null)
            {
                var payload = new DiagnosticsPayload(
                    expressionSummary: string.Empty,
                    translatedQueryJson: options.IncludeValuesInDiagnostics ? plan.RewrittenIr.Filter?.NodeType ?? string.Empty : string.Empty,
                    executionStrategy: plan.Strategy.ToString(),
                    translationElapsedTicks: plan.TranslationElapsedTicks,
                    executionElapsedTicks: executionTicks,
                    timestamp: DateTimeOffset.UtcNow);

                options.DiagnosticsSink.OnQueryTranslated(payload);
                options.DiagnosticsSink.OnQueryExecuted(payload, executionException);
            }
        }

        return result;
    }

    private static async Task<TResult> ExecuteScalarWithDiagnosticsAsync<T, TResult>(
        LinqToMongoDbOptions options,
        QueryPlan plan,
        Func<Task<TResult>> execute,
        string dbOperation,
        CancellationToken ct)
    {
        var sw = Stopwatch.GetTimestamp();
        using var activity = LinqToMongoDbActivitySource.Source.StartActivity("linq_to_mongodb.execute");
        activity?.SetTag("db.system", "mongodb");
        activity?.SetTag("db.operation", dbOperation);

        Exception? executionException = null;
        TResult result;
        try
        {
            result = await execute().ConfigureAwait(false);
            activity?.SetStatus(ActivityStatusCode.Ok);
        }
        catch (Exception ex)
        {
            executionException = ex;
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
        finally
        {
            long executionTicks = Stopwatch.GetTimestamp() - sw;
            if (options.DiagnosticsSink is not null)
            {
                var payload = new DiagnosticsPayload(
                    expressionSummary: string.Empty,
                    translatedQueryJson: string.Empty,
                    executionStrategy: plan.Strategy.ToString(),
                    translationElapsedTicks: plan.TranslationElapsedTicks,
                    executionElapsedTicks: executionTicks,
                    timestamp: DateTimeOffset.UtcNow);

                options.DiagnosticsSink.OnQueryTranslated(payload);
                options.DiagnosticsSink.OnQueryExecuted(payload, executionException);
            }
        }

        return result;
    }
}

internal static class TerminalKindHelper
{
    internal static readonly Domain.Nodes.TerminalKind ToList = Domain.Nodes.TerminalKind.ToList;
    internal static readonly Domain.Nodes.TerminalKind First = Domain.Nodes.TerminalKind.First;
    internal static readonly Domain.Nodes.TerminalKind FirstOrDefault = Domain.Nodes.TerminalKind.FirstOrDefault;
    internal static readonly Domain.Nodes.TerminalKind Single = Domain.Nodes.TerminalKind.Single;
    internal static readonly Domain.Nodes.TerminalKind SingleOrDefault = Domain.Nodes.TerminalKind.SingleOrDefault;
    internal static readonly Domain.Nodes.TerminalKind Count = Domain.Nodes.TerminalKind.Count;
    internal static readonly Domain.Nodes.TerminalKind Any = Domain.Nodes.TerminalKind.Any;
}
