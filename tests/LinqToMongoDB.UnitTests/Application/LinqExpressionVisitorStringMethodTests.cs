using FluentAssertions;
using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Application;

/// <summary>
/// Tests for string method support (Contains, StartsWith, EndsWith) and GroupBy in the visitor.
/// </summary>
public sealed class LinqExpressionVisitorStringMethodTests
{
    private readonly LinqExpressionVisitor _visitor = new();
    private readonly LinqToMongoDbOptions _options = LinqToMongoDbOptions.Default;

    private sealed class Product
    {
        public string Name { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }

    [Fact]
    public void Visit_StringContains_ProducesRegexNode()
    {
        var queryable = new List<Product>().AsQueryable()
            .Where(p => p.Name.Contains("mongo"));
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Filter.Should().BeOfType<RegexNode>();
        var regex = (RegexNode)ir.Filter!;
        regex.Field.Path.Should().Be("Name");
        regex.Pattern.Should().Be("mongo");
    }

    [Fact]
    public void Visit_StringStartsWith_ProducesRegexNodeWithCaret()
    {
        var queryable = new List<Product>().AsQueryable()
            .Where(p => p.Name.StartsWith("lin"));
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Filter.Should().BeOfType<RegexNode>();
        var regex = (RegexNode)ir.Filter!;
        regex.Pattern.Should().StartWith("^");
    }

    [Fact]
    public void Visit_StringEndsWith_ProducesRegexNodeWithDollar()
    {
        var queryable = new List<Product>().AsQueryable()
            .Where(p => p.Name.EndsWith("db"));
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Filter.Should().BeOfType<RegexNode>();
        var regex = (RegexNode)ir.Filter!;
        regex.Pattern.Should().EndWith("$");
    }

    [Fact]
    public void Visit_GroupBy_ProducesGroupNode()
    {
        var queryable = new List<Product>().AsQueryable()
            .GroupBy(p => p.Category);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Group.Should().NotBeNull();
        ir.Group!.Key.Path.Should().Be("Category");
    }

    [Fact]
    public void Visit_SelectSimpleMember_ProducesProjectionNode()
    {
        var queryable = new List<Product>().AsQueryable()
            .Select(p => p.Name);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Projection.Should().NotBeNull();
        ir.Projection!.IncludedFields.Should().Contain("Name");
    }

    [Fact]
    public void Visit_Distinct_SetsTerminalToDistinct()
    {
        var queryable = new List<Product>().AsQueryable().Distinct();
        var ir = _visitor.Visit(queryable.Expression, _options);
        ir.Terminal.Should().Be(TerminalKind.Distinct);
    }

    [Fact]
    public void Visit_WhereWithAndedStringContains_ProducesAndNode()
    {
        var queryable = new List<Product>().AsQueryable()
            .Where(p => p.Name.Contains("test") && p.Category == "books");
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Filter.Should().BeOfType<AndNode>();
    }

    [Fact]
    public void Visit_SelectMany_ThrowsNotSupportedLinqOperatorException()
    {
        // SelectMany is deferred to v2
        var people = new List<string>().AsQueryable();
        var expr = people.SelectMany(s => s.ToCharArray().AsQueryable()).Expression;

        var act = () => _visitor.Visit(expr, _options);
        act.Should().Throw<NotSupportedLinqOperatorException>()
           .Where(e => e.OperatorName == "SelectMany");
    }

    [Fact]
    public void Visit_CancellationRequested_ThrowsOperationCanceledException()
    {
        var expr = new List<Product>().AsQueryable().Where(p => p.Price > 0).Expression;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var act = () => _visitor.Visit(expr, _options, cts.Token);
        act.Should().Throw<OperationCanceledException>();
    }
}
