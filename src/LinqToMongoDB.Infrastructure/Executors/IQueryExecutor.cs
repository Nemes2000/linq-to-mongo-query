using LinqToMongoDB.Application.Services;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Executors;

public interface IQueryExecutor<T>
{
    Task<object?> ExecuteAsync(QueryPlan plan, IMongoCollection<T> collection, CancellationToken ct);
}
