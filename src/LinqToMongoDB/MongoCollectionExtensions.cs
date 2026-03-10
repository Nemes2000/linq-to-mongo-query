using LinqToMongoDB.Domain.ValueObjects;
using MongoDB.Driver;

namespace LinqToMongoDB;

public static class MongoCollectionExtensions
{
    /// <summary>
    /// Returns an IQueryable&lt;T&gt; backed by a MongoDB collection.
    /// LINQ operators can be chained; execution only occurs when a terminal async method is called.
    /// </summary>
    public static IQueryable<T> AsLinqQueryable<T>(
        this IMongoCollection<T> collection,
        LinqToMongoDbOptions? options = null)
    {
        if (collection is null) throw new ArgumentNullException(nameof(collection));
        return new MongoQueryable<T>(collection, options);
    }
}
