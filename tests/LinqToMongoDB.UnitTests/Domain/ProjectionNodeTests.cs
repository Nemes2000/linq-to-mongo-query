using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class ProjectionNodeTests
{
    [Fact]
    public void ProjectionNode_DefaultConstructor_HasEmptyLists()
    {
        var node = new ProjectionNode();
        node.IncludedFields.Should().BeEmpty();
        node.ExcludedFields.Should().BeEmpty();
        node.ComputedFields.Should().BeEmpty();
    }

    [Fact]
    public void ProjectionNode_WithIncludedFields_SetsCorrectly()
    {
        var node = new ProjectionNode(includedFields: new[] { "name", "age" });
        node.IncludedFields.Should().BeEquivalentTo(new[] { "name", "age" });
    }

    [Fact]
    public void ProjectionNode_WithExcludedFields_SetsCorrectly()
    {
        var node = new ProjectionNode(excludedFields: new[] { "_id" });
        node.ExcludedFields.Should().BeEquivalentTo(new[] { "_id" });
    }

    [Fact]
    public void ComputedField_SetsOutputNameAndExpression()
    {
        var computed = new ComputedField("fullName", "$concat($firstName, ' ', $lastName)");
        computed.OutputName.Should().Be("fullName");
        computed.Expression.Should().Be("$concat($firstName, ' ', $lastName)");
    }

    [Fact]
    public void ComputedField_NullOutputName_ThrowsArgumentNullException()
    {
        var act = () => new ComputedField(null!, "expr");
        act.Should().Throw<ArgumentNullException>();
    }
}
