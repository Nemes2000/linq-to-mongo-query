using FluentAssertions;
using LinqToMongoDB.Domain.ValueObjects;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace LinqToMongoDB.UnitTests.Facade;

// Must be public for Moq/Castle to proxy IMongoCollection<Widget>
public sealed class Widget
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public sealed class MongoQueryableTests
{
    private static IMongoCollection<Widget> MockCollection()
    {
        var mock = new Mock<IMongoCollection<Widget>>();
        mock.Setup(c => c.CollectionNamespace)
            .Returns(new CollectionNamespace("testdb", "widgets"));
        return mock.Object;
    }

    [Fact]
    public void AsLinqQueryable_ReturnsMongoQueryable()
    {
        var collection = MockCollection();
        var queryable = collection.AsLinqQueryable();
        queryable.Should().NotBeNull();
        queryable.Should().BeAssignableTo<IQueryable<Widget>>();
    }

    [Fact]
    public void AsLinqQueryable_WithOptions_UsesOptions()
    {
        var collection = MockCollection();
        var opts = new LinqToMongoDbOptions { MaxExpressionDepth = 10 };
        var queryable = collection.AsLinqQueryable(opts);
        queryable.Should().NotBeNull();
    }

    [Fact]
    public void MongoQueryable_ElementType_IsT()
    {
        var collection = MockCollection();
        var queryable = collection.AsLinqQueryable();
        queryable.ElementType.Should().Be(typeof(Widget));
    }

    [Fact]
    public void MongoQueryable_GetEnumerator_ThrowsInvalidOperationException()
    {
        var collection = MockCollection();
        var queryable = collection.AsLinqQueryable();
        var act = () => queryable.GetEnumerator();
        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*synchronous enumeration*");
    }

    [Fact]
    public void MongoQueryable_WhereChain_ReturnsIQueryable()
    {
        var collection = MockCollection();
        var queryable = collection.AsLinqQueryable()
            .Where(w => w.Quantity > 0);
        queryable.Should().NotBeNull();
        queryable.Should().BeAssignableTo<IQueryable<Widget>>();
    }

    [Fact]
    public void MongoQueryable_Provider_IsSelf()
    {
        var collection = MockCollection();
        var mq = collection.AsLinqQueryable() as MongoQueryable<Widget>;
        mq.Should().NotBeNull();
        mq!.Provider.Should().BeSameAs(mq);
    }
}
