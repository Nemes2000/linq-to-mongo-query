using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Infrastructure.Builders;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Executors;

public sealed class ScalarExecutor<T>
{
    private readonly MongoFilterBuilder<T> _filterBuilder = new();
    private readonly MongoSortBuilder<T> _sortBuilder = new();

    public async Task<long> ExecuteCountAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        return await collection.CountDocumentsAsync(filter, cancellationToken: ct).ConfigureAwait(false);
    }

    public async Task<bool> ExecuteAnyAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        var options = new CountOptions { Limit = 1 };
        long count = await collection.CountDocumentsAsync(filter, options, ct).ConfigureAwait(false);
        return count > 0;
    }

    public async Task<T?> ExecuteFirstOrDefaultAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        var sort = _sortBuilder.Build(plan.RewrittenIr.Sorts);
        var findOptions = new FindOptions<T> { Limit = 1 };
        if (plan.RewrittenIr.Sorts.Count > 0)
            findOptions.Sort = sort;

        using var cursor = await collection.FindAsync(filter, findOptions, ct).ConfigureAwait(false);
        return await cursor.FirstOrDefaultAsync(ct).ConfigureAwait(false);
    }

    public async Task<T> ExecuteFirstAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var result = await ExecuteFirstOrDefaultAsync(plan, collection, ct).ConfigureAwait(false);
        if (result is null)
            throw new InvalidOperationException("Sequence contains no elements.");
        return result;
    }

    public async Task<T?> ExecuteSingleOrDefaultAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        // Implicit Limit=2 was injected by QueryPlanner
        var findOptions = new FindOptions<T> { Limit = 2 };

        using var cursor = await collection.FindAsync(filter, findOptions, ct).ConfigureAwait(false);
        var results = await cursor.ToListAsync(ct).ConfigureAwait(false);

        return results.Count switch
        {
            0 => default,
            1 => results[0],
            _ => throw new InvalidOperationException("Sequence contains more than one element.")
        };
    }

    public async Task<T> ExecuteSingleAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        var findOptions = new FindOptions<T> { Limit = 2 };

        using var cursor = await collection.FindAsync(filter, findOptions, ct).ConfigureAwait(false);
        var results = await cursor.ToListAsync(ct).ConfigureAwait(false);

        return results.Count switch
        {
            0 => throw new InvalidOperationException("Sequence contains no elements."),
            1 => results[0],
            _ => throw new InvalidOperationException("Sequence contains more than one element.")
        };
    }

    public async Task<List<TField>> ExecuteDistinctAsync<TField>(
        string fieldName,
        QueryPlan plan,
        IMongoCollection<T> collection,
        CancellationToken ct)
    {
        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        using var cursor = await collection.DistinctAsync<TField>(fieldName, filter, cancellationToken: ct).ConfigureAwait(false);
        return await cursor.ToListAsync(ct).ConfigureAwait(false);
    }
}
