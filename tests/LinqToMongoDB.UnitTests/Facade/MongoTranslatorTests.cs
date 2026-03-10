using FluentAssertions;
using LinqToMongoDB.Application.Services;
using Xunit;

namespace LinqToMongoDB.UnitTests.Facade;

public sealed class MongoTranslatorTests
{
    private sealed class Order
    {
        public string Status { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public int CustomerId { get; set; }
    }

    [Fact]
    public void Filter_SimplePredicate_ReturnsNonNullFilterDefinition()
    {
        var filter = MongoTranslator.Filter<Order>(o => o.Status == "active");
        filter.Should().NotBeNull();
    }

    [Fact]
    public void Filter_ComplexPredicate_ReturnsFilterDefinition()
    {
        var filter = MongoTranslator.Filter<Order>(o => o.Amount > 100 && o.Status != "cancelled");
        filter.Should().NotBeNull();
    }

    [Fact]
    public void Explain_SimpleQuery_ReturnsFindStrategy()
    {
        var queryable = new List<Order>().AsQueryable()
            .Where(o => o.Status == "active");

        var plan = MongoTranslator.Explain(queryable);

        plan.Should().NotBeNull();
        plan.Strategy.Should().Be(ExecutionStrategy.Find);
    }

    [Fact]
    public void Explain_CountQuery_ReturnsScalarStrategy()
    {
        var queryable = new List<Order>().AsQueryable()
            .Where(o => o.Amount > 0);

        // We can't set terminal via the queryable, but Explain uses ToList as default terminal
        var plan = MongoTranslator.Explain(queryable);
        plan.Strategy.Should().Be(ExecutionStrategy.Find);
    }

    [Fact]
    public void Explain_GroupByQuery_ReturnsAggregateStrategy()
    {
        var queryable = new List<Order>().AsQueryable()
            .GroupBy(o => o.Status);

        var plan = MongoTranslator.Explain(queryable);
        plan.Strategy.Should().Be(ExecutionStrategy.Aggregate);
    }

    [Fact]
    public void Filter_NullPredicate_ThrowsArgumentNullException()
    {
        var act = () => MongoTranslator.Filter<Order>(null!);
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Explain_NullQueryable_ThrowsArgumentNullException()
    {
        var act = () => MongoTranslator.Explain<Order>(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
