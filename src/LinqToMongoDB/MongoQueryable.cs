using System.Collections;
using System.Linq.Expressions;
using LinqToMongoDB.Domain.ValueObjects;
using MongoDB.Driver;

namespace LinqToMongoDB;

/// <summary>
/// Implements IQueryable&lt;T&gt; and IQueryProvider over a MongoDB collection.
/// LINQ method chains accumulate expression tree nodes; the tree is translated
/// and executed only when a terminal async method is called.
/// GetEnumerator() throws InvalidOperationException — async-only per ADR 0006.
/// </summary>
public sealed class MongoQueryable<T> : IQueryable<T>, IOrderedQueryable<T>, IQueryProvider
{
    private readonly IMongoCollection<T> _collection;
    private readonly LinqToMongoDbOptions _options;
    private readonly Expression _expression;

    public MongoQueryable(IMongoCollection<T> collection, LinqToMongoDbOptions? options = null)
    {
        _collection = collection ?? throw new ArgumentNullException(nameof(collection));
        _options = options ?? LinqToMongoDbOptions.Default;
        _expression = Expression.Constant(this);
    }

    private MongoQueryable(IMongoCollection<T> collection, LinqToMongoDbOptions options, Expression expression)
    {
        _collection = collection;
        _options = options;
        _expression = expression;
    }

    // IQueryable<T>
    public Type ElementType => typeof(T);
    public Expression Expression => _expression;
    public IQueryProvider Provider => this;

    // IEnumerable<T> — throws per ADR 0006 (async-only)
    public IEnumerator<T> GetEnumerator() =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous enumeration. Use ToListAsync(), FirstOrDefaultAsync(), or other async terminal methods.");

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // IQueryProvider
    public IQueryable CreateQuery(Expression expression) =>
        new MongoQueryable<T>(_collection, _options, expression);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression)
    {
        // When TElement == T (common case: Where/OrderBy/Take/Skip), keep the same typed queryable.
        // When TElement != T (e.g. after Select), the expression tree is still valid for traversal
        // by LinqExpressionVisitor, but the typed wrapper must be TElement for IQueryable<TElement>.
        // We create a MongoQueryable<TElement> sharing the same underlying collection reference
        // via object boxing — the collection type mismatch is intentional: for v1 projection support
        // the visitor reads the expression tree only and does not call back into the collection typed param.
        if (typeof(TElement) == typeof(T))
            return (IQueryable<TElement>)(object)new MongoQueryable<T>(_collection, _options, expression);

        // For cross-type projections: return a shell queryable that holds the expression.
        // Execution will re-resolve via the expression tree's source queryable.
        return new ProjectedQueryable<TElement>(expression, _options);
    }

    public object? Execute(Expression expression) =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous execution. Use async terminal methods.");

    public TResult Execute<TResult>(Expression expression) =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous execution. Use async terminal methods.");

    internal IMongoCollection<T> Collection => _collection;
    internal LinqToMongoDbOptions Options => _options;
}
