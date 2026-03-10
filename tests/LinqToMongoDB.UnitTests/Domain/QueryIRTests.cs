using FluentAssertions;
using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class QueryIRTests
{
    [Fact]
    public void WithFilter_ReturnsNewInstance_WithFilterSet()
    {
        var ir = new QueryIR();
        var field = new FieldReference("name");
        var value = new ConstantValue("Alice", typeof(string));
        var filter = new EqualNode(field, value);

        var newIr = ir.WithFilter(filter);

        newIr.Should().NotBeSameAs(ir);
        newIr.Filter.Should().BeSameAs(filter);
        ir.Filter.Should().BeNull("original should be unchanged");
    }

    [Fact]
    public void WithSort_AppendsSort_ReturnsNewInstance()
    {
        var ir = new QueryIR();
        var sort = new SortNode(new FieldReference("createdAt"), SortDirection.Descending);

        var newIr = ir.WithSort(sort);

        newIr.Sorts.Should().HaveCount(1);
        newIr.Sorts[0].Should().BeSameAs(sort);
        ir.Sorts.Should().BeEmpty("original is unchanged");
    }

    [Fact]
    public void Seal_SetsIsImmutableTrue()
    {
        var ir = new QueryIR();
        ir.IsImmutable.Should().BeFalse();

        ir.Seal();

        ir.IsImmutable.Should().BeTrue();
    }

    [Fact]
    public void WithFilter_AfterSeal_ThrowsInvalidOperationException()
    {
        var ir = new QueryIR();
        ir.Seal();
        var filter = new EqualNode(new FieldReference("x"), new ConstantValue(1, typeof(int)));

        var act = () => ir.WithFilter(filter);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*IsImmutable=true*");
    }

    [Fact]
    public void WithPagination_SetsLimitAndSkip()
    {
        var ir = new QueryIR();
        var pagination = new PaginationNode(limit: 10, skip: 5);

        var newIr = ir.WithPagination(pagination);

        newIr.Pagination!.Limit.Should().Be(10);
        newIr.Pagination.Skip.Should().Be(5);
    }

    [Fact]
    public void WithTerminal_SetsTerminalKind()
    {
        var ir = new QueryIR();
        var newIr = ir.WithTerminal(TerminalKind.Count);
        newIr.Terminal.Should().Be(TerminalKind.Count);
    }
}
