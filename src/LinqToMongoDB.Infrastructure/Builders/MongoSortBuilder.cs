using LinqToMongoDB.Domain.Nodes;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Builders;

public sealed class MongoSortBuilder<T>
{
    public SortDefinition<T> Build(IReadOnlyList<SortNode> sorts)
    {
        if (sorts is null || sorts.Count == 0)
            return Builders<T>.Sort.Combine();

        var sortDefs = sorts.Select(s =>
            s.Direction == LinqToMongoDB.Domain.Nodes.SortDirection.Ascending
                ? Builders<T>.Sort.Ascending(s.Field.Path)
                : Builders<T>.Sort.Descending(s.Field.Path));

        return Builders<T>.Sort.Combine(sortDefs);
    }
}
