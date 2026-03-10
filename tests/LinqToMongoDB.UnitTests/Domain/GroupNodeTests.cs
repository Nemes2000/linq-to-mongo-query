using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class GroupNodeTests
{
    [Fact]
    public void GroupNode_HasSingleKey_ReturnsTrue()
    {
        var key = new FieldReference("category");
        var node = new GroupNode(key, Array.Empty<AccumulatorNode>());
        node.HasSingleKey().Should().BeTrue();
    }

    [Fact]
    public void GroupNode_HoldsKeyAndAccumulators()
    {
        var key = new FieldReference("status");
        var accumulators = new[]
        {
            new AccumulatorNode(AccumulatorKind.Count),
            new AccumulatorNode(AccumulatorKind.Sum, new FieldReference("amount"))
        };
        var node = new GroupNode(key, accumulators);

        node.Key.Path.Should().Be("status");
        node.Accumulators.Should().HaveCount(2);
    }

    [Fact]
    public void AccumulatorNode_Count_HasNoField()
    {
        var acc = new AccumulatorNode(AccumulatorKind.Count);
        acc.Kind.Should().Be(AccumulatorKind.Count);
        acc.Field.Should().BeNull();
    }

    [Fact]
    public void AccumulatorNode_Sum_HasField()
    {
        var field = new FieldReference("price");
        var acc = new AccumulatorNode(AccumulatorKind.Sum, field);
        acc.Kind.Should().Be(AccumulatorKind.Sum);
        acc.Field.Should().BeSameAs(field);
    }

    [Fact]
    public void GroupNode_NullKey_ThrowsArgumentNullException()
    {
        var act = () => new GroupNode(null!, Array.Empty<AccumulatorNode>());
        act.Should().Throw<ArgumentNullException>();
    }
}
