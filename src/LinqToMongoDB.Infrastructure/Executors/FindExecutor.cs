using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Infrastructure.Builders;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Executors;

public sealed class FindExecutor<T>
{
    private readonly MongoFilterBuilder<T> _filterBuilder = new();
    private readonly MongoSortBuilder<T> _sortBuilder = new();

    public async Task<List<T>> ExecuteAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        if (collection is null) throw new ArgumentNullException(nameof(collection));

        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        var sort = _sortBuilder.Build(plan.RewrittenIr.Sorts);
        var findOptions = BuildFindOptions(plan);

        using var cursor = await collection.FindAsync(filter, findOptions, ct).ConfigureAwait(false);
        return await cursor.ToListAsync(ct).ConfigureAwait(false);
    }

    public async Task<T?> ExecuteFirstOrDefaultAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct)
    {
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        if (collection is null) throw new ArgumentNullException(nameof(collection));

        var filter = _filterBuilder.Build(plan.RewrittenIr.Filter);
        var findOptions = BuildFindOptions(plan, limitOverride: 1);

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

    private FindOptions<T>? BuildFindOptions(QueryPlan plan, int? limitOverride = null)
    {
        var ir = plan.RewrittenIr;
        var options = new FindOptions<T>();

        if (ir.Sorts.Count > 0)
            options.Sort = _sortBuilder.Build(ir.Sorts);

        if (ir.Pagination is not null || limitOverride.HasValue)
        {
            options.Limit = limitOverride ?? (ir.Pagination?.Limit > 0 ? ir.Pagination.Limit : null);
            options.Skip = ir.Pagination?.Skip > 0 ? ir.Pagination.Skip : null;
        }

        return options;
    }
}
