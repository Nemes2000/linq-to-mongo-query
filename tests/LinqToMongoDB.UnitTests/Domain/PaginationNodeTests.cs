using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class PaginationNodeTests
{
    [Fact]
    public void Constructor_ValidValues_SetsLimitAndSkip()
    {
        var node = new PaginationNode(limit: 10, skip: 5);
        node.Limit.Should().Be(10);
        node.Skip.Should().Be(5);
    }

    [Fact]
    public void Constructor_NegativeLimit_ThrowsArgumentOutOfRangeException()
    {
        var act = () => new PaginationNode(limit: -1, skip: 0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Constructor_NegativeSkip_ThrowsArgumentOutOfRangeException()
    {
        var act = () => new PaginationNode(limit: 0, skip: -5);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
