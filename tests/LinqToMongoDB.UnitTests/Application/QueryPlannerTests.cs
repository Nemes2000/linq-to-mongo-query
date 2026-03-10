using FluentAssertions;
using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Application;

public sealed class QueryPlannerTests
{
    private readonly QueryPlanner _planner = new();
    private readonly LinqToMongoDbOptions _options = LinqToMongoDbOptions.Default;

    [Fact]
    public void Plan_NoGroupNoScalarTerminal_ReturnsFind()
    {
        var ir = BuildSealedIR(TerminalKind.ToList);
        var plan = _planner.Plan(ir, _options);
        plan.Strategy.Should().Be(ExecutionStrategy.Find);
    }

    [Fact]
    public void Plan_WithGroup_ReturnsAggregate()
    {
        var ir = BuildSealedIR(TerminalKind.ToList, withGroup: true);
        var plan = _planner.Plan(ir, _options);
        plan.Strategy.Should().Be(ExecutionStrategy.Aggregate);
    }

    [Fact]
    public void Plan_CountTerminal_ReturnsScalar()
    {
        var ir = BuildSealedIR(TerminalKind.Count);
        var plan = _planner.Plan(ir, _options);
        plan.Strategy.Should().Be(ExecutionStrategy.Scalar);
    }

    [Fact]
    public void Plan_AnyTerminal_ReturnsScalar()
    {
        var ir = BuildSealedIR(TerminalKind.Any);
        var plan = _planner.Plan(ir, _options);
        plan.Strategy.Should().Be(ExecutionStrategy.Scalar);
    }

    [Fact]
    public void Plan_SingleTerminal_InjectsImplicitLimit2()
    {
        var ir = BuildSealedIR(TerminalKind.Single);
        var plan = _planner.Plan(ir, _options);

        plan.Strategy.Should().Be(ExecutionStrategy.Scalar);
        plan.RewrittenIr.Pagination!.Limit.Should().Be(2);
    }

    [Fact]
    public void Plan_SingleOrDefaultTerminal_InjectsImplicitLimit2()
    {
        var ir = BuildSealedIR(TerminalKind.SingleOrDefault);
        var plan = _planner.Plan(ir, _options);

        plan.RewrittenIr.Pagination!.Limit.Should().Be(2);
    }

    [Fact]
    public void Plan_ReturnsTranslationElapsedTicks()
    {
        var ir = BuildSealedIR(TerminalKind.ToList);
        var plan = _planner.Plan(ir, _options);
        plan.TranslationElapsedTicks.Should().BeGreaterThanOrEqualTo(0);
    }

    private static QueryIR BuildSealedIR(TerminalKind terminal, bool withGroup = false)
    {
        var ir = new QueryIR(terminal: terminal);
        if (withGroup)
        {
            var groupKey = new FieldReference("category");
            ir = new QueryIR(
                filter: null,
                sorts: Array.Empty<SortNode>(),
                group: new GroupNode(groupKey, Array.Empty<AccumulatorNode>()),
                terminal: terminal,
                isImmutable: false);
        }
        ir.Seal();
        return ir;
    }
}
