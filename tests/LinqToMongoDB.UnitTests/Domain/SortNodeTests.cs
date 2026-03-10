using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class SortNodeTests
{
    [Fact]
    public void SortNode_Ascending_SetsFieldAndDirection()
    {
        var field = new FieldReference("createdAt");
        var node = new SortNode(field, SortDirection.Ascending);
        node.Field.Should().BeSameAs(field);
        node.Direction.Should().Be(SortDirection.Ascending);
    }

    [Fact]
    public void SortNode_Descending_SetsDirection()
    {
        var node = new SortNode(new FieldReference("score"), SortDirection.Descending);
        node.Direction.Should().Be(SortDirection.Descending);
    }

    [Fact]
    public void SortNode_NullField_ThrowsArgumentNullException()
    {
        var act = () => new SortNode(null!, SortDirection.Ascending);
        act.Should().Throw<ArgumentNullException>();
    }
}
