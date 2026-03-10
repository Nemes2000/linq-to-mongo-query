using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using LinqToMongoDB.Infrastructure.Builders;
using Xunit;

namespace LinqToMongoDB.UnitTests.Infrastructure;

public sealed class MongoSortBuilderTests
{
    private readonly MongoSortBuilder<SampleDoc> _builder = new();

    private sealed class SampleDoc
    {
        public string Name { get; set; } = string.Empty;
        public int Age { get; set; }
    }

    [Fact]
    public void Build_NullList_ReturnsCombinedEmpty()
    {
        var result = _builder.Build(null!);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_EmptyList_ReturnsCombinedEmpty()
    {
        var result = _builder.Build(Array.Empty<SortNode>());
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_SingleAscendingSort_ReturnsDefinition()
    {
        var sorts = new[] { new SortNode(new FieldReference("Name"), SortDirection.Ascending) };
        var result = _builder.Build(sorts);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_SingleDescendingSort_ReturnsDefinition()
    {
        var sorts = new[] { new SortNode(new FieldReference("Age"), SortDirection.Descending) };
        var result = _builder.Build(sorts);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_MultipleSort_ReturnsDefinition()
    {
        var sorts = new[]
        {
            new SortNode(new FieldReference("Name"), SortDirection.Ascending),
            new SortNode(new FieldReference("Age"), SortDirection.Descending)
        };
        var result = _builder.Build(sorts);
        result.Should().NotBeNull();
    }
}
