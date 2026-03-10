using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using LinqToMongoDB.Infrastructure.Builders;
using MongoDB.Driver;
using Xunit;

namespace LinqToMongoDB.UnitTests.Infrastructure;

/// <summary>
/// Tests that MongoFilterBuilder produces non-null, well-formed FilterDefinition objects
/// for each node type. We don't deserialize/render the filter (that requires a registered
/// BSON serializer for T), but we verify the builder maps each node without throwing.
/// </summary>
public sealed class MongoFilterBuilderTests
{
    private readonly MongoFilterBuilder<SampleDoc> _builder = new();

    private sealed class SampleDoc
    {
        public string Name { get; set; } = string.Empty;
        public int Age { get; set; }
        public bool IsActive { get; set; }
    }

    private static FieldReference F(string path) => new(path);
    private static ConstantValue V(object v) => new(v, v.GetType());

    [Fact]
    public void Build_NullFilter_ReturnsEmpty()
    {
        var result = _builder.Build(null);
        result.Should().NotBeNull();
        result.Should().Be(Builders<SampleDoc>.Filter.Empty);
    }

    [Fact]
    public void Build_EqualNode_ReturnsFilterDefinition()
    {
        var node = new EqualNode(F("Name"), V("Alice"));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_NotEqualNode_ReturnsFilterDefinition()
    {
        var node = new NotEqualNode(F("Age"), V(0));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_GreaterThanNode_ReturnsFilterDefinition()
    {
        var node = new GreaterThanNode(F("Age"), V(18));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_LessThanNode_ReturnsFilterDefinition()
    {
        var node = new LessThanNode(F("Age"), V(65));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_GreaterThanOrEqualNode_ReturnsFilterDefinition()
    {
        var node = new GreaterThanOrEqualNode(F("Age"), V(0));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_LessThanOrEqualNode_ReturnsFilterDefinition()
    {
        var node = new LessThanOrEqualNode(F("Age"), V(100));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_AndNode_ReturnsFilterDefinition()
    {
        var node = new AndNode(
            new EqualNode(F("Name"), V("Bob")),
            new GreaterThanNode(F("Age"), V(18)));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_OrNode_ReturnsFilterDefinition()
    {
        var node = new OrNode(
            new EqualNode(F("Name"), V("Alice")),
            new EqualNode(F("Name"), V("Bob")));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_NotNode_ReturnsFilterDefinition()
    {
        var node = new NotNode(new EqualNode(F("IsActive"), V(false)));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_InNode_ReturnsFilterDefinition()
    {
        var values = new[] { new ConstantValue("a", typeof(string)), new ConstantValue("b", typeof(string)) };
        var node = new InNode(F("Name"), values);
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_ContainsNode_ReturnsFilterDefinition()
    {
        var node = new ContainsNode(F("Name"), V("ali"));
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }

    [Fact]
    public void Build_RegexNode_ReturnsFilterDefinition()
    {
        var node = new RegexNode(F("Name"), "^alice", "i");
        var result = _builder.Build(node);
        result.Should().NotBeNull();
    }
}
