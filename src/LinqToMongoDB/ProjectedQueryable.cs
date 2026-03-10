using System.Collections;
using System.Linq.Expressions;
using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB;

/// <summary>
/// Lightweight IQueryable&lt;T&gt; shell for cross-type projections (e.g. after Select).
/// Does not hold a typed collection reference; the expression tree is sufficient for visitor traversal.
/// </summary>
internal sealed class ProjectedQueryable<T> : IQueryable<T>, IQueryProvider
{
    private readonly LinqToMongoDbOptions _options;

    public ProjectedQueryable(Expression expression, LinqToMongoDbOptions options)
    {
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public Type ElementType => typeof(T);
    public Expression Expression { get; }
    public IQueryProvider Provider => this;

    public IEnumerator<T> GetEnumerator() =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous enumeration. Use async terminal methods.");

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public IQueryable CreateQuery(Expression expression) =>
        new ProjectedQueryable<T>(expression, _options);

    public IQueryable<TElement> CreateQuery<TElement>(Expression expression) =>
        new ProjectedQueryable<TElement>(expression, _options);

    public object? Execute(Expression expression) =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous execution. Use async terminal methods.");

    public TResult Execute<TResult>(Expression expression) =>
        throw new InvalidOperationException(
            "LinqToMongoDB does not support synchronous execution. Use async terminal methods.");
}
