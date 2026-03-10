using FluentAssertions;
using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Application;

public sealed class LinqExpressionVisitorTests
{
    private readonly LinqExpressionVisitor _visitor = new();
    private readonly LinqToMongoDbOptions _options = LinqToMongoDbOptions.Default;

    private sealed class Person
    {
        public string Name { get; set; } = string.Empty;
        public int Age { get; set; }
        public string Email { get; set; } = string.Empty;
        public Address Address { get; set; } = new();
    }

    private sealed class Address
    {
        public string City { get; set; } = string.Empty;
    }

    [Fact]
    public void Visit_SimpleEquality_ProducesEqualNode()
    {
        var expr = GetWhere((Person p) => p.Name == "Alice");
        var ir = _visitor.Visit(expr, _options);

        ir.Filter.Should().BeOfType<EqualNode>();
        var eq = (EqualNode)ir.Filter!;
        eq.Field.Path.Should().Be("Name");
    }

    [Fact]
    public void Visit_AndExpression_ProducesAndNode()
    {
        var expr = GetWhere((Person p) => p.Age > 18 && p.Name == "Bob");
        var ir = _visitor.Visit(expr, _options);

        ir.Filter.Should().BeOfType<AndNode>();
    }

    [Fact]
    public void Visit_OrExpression_ProducesOrNode()
    {
        var expr = GetWhere((Person p) => p.Age < 10 || p.Age > 60);
        var ir = _visitor.Visit(expr, _options);

        ir.Filter.Should().BeOfType<OrNode>();
    }

    [Fact]
    public void Visit_NotExpression_ProducesNotNode()
    {
        var expr = GetWhere((Person p) => !(p.Name == "Eve"));
        var ir = _visitor.Visit(expr, _options);

        ir.Filter.Should().BeOfType<NotNode>();
    }

    [Fact]
    public void Visit_OrderBy_AddsSortNodeAscending()
    {
        var queryable = new List<Person>().AsQueryable().OrderBy(p => p.Name);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Sorts.Should().HaveCount(1);
        ir.Sorts[0].Direction.Should().Be(SortDirection.Ascending);
        ir.Sorts[0].Field.Path.Should().Be("Name");
    }

    [Fact]
    public void Visit_OrderByDescending_AddsSortNodeDescending()
    {
        var queryable = new List<Person>().AsQueryable().OrderByDescending(p => p.Age);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Sorts.Should().HaveCount(1);
        ir.Sorts[0].Direction.Should().Be(SortDirection.Descending);
    }

    [Fact]
    public void Visit_Take_SetsPaginationLimit()
    {
        var queryable = new List<Person>().AsQueryable().Take(20);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Pagination!.Limit.Should().Be(20);
    }

    [Fact]
    public void Visit_Skip_SetsPaginationSkip()
    {
        var queryable = new List<Person>().AsQueryable().Skip(10);
        var ir = _visitor.Visit(queryable.Expression, _options);

        ir.Pagination!.Skip.Should().Be(10);
    }

    [Fact]
    public void Visit_UnsupportedOperator_ThrowsNotSupportedLinqOperatorException()
    {
        // Join is explicitly unsupported in v1
        var people = new List<Person>().AsQueryable();
        var addresses = new List<Address>().AsQueryable();
        var joinExpr = people.Join(addresses, p => p.Name, a => a.City, (p, a) => p).Expression;

        var act = () => _visitor.Visit(joinExpr, _options);
        act.Should().Throw<NotSupportedLinqOperatorException>()
            .Where(e => e.OperatorName == "Join");
    }

    [Fact]
    public void Visit_ExceedsMaxDepth_ThrowsLinqTranslationException()
    {
        var expr = GetWhere((Person p) => p.Age > 1);
        var opts = new LinqToMongoDbOptions { MaxExpressionDepth = 1 };

        var act = () => _visitor.Visit(expr, opts);
        act.Should().Throw<LinqTranslationException>()
            .Where(e => e.ExpressionNodeType == "ExpressionDepthExceeded");
    }

    [Fact]
    public void Visit_SetsIsImmutableOnResultIR()
    {
        var expr = GetWhere((Person p) => p.Age > 0);
        var ir = _visitor.Visit(expr, _options);
        ir.IsImmutable.Should().BeTrue();
    }

    [Fact]
    public void Visit_CapturedVariable_ExtractsValue()
    {
        int minAge = 21;
        var expr = GetWhere((Person p) => p.Age >= minAge);
        var ir = _visitor.Visit(expr, _options);

        ir.Filter.Should().BeOfType<GreaterThanOrEqualNode>();
        var gte = (GreaterThanOrEqualNode)ir.Filter!;
        gte.Value.RawValue.Should().Be(21);
    }

    private static System.Linq.Expressions.Expression GetWhere<T>(
        System.Linq.Expressions.Expression<Func<T, bool>> predicate)
    {
        return new List<T>().AsQueryable().Where(predicate).Expression;
    }
}
