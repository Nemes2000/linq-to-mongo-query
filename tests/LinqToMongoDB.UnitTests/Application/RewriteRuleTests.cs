using FluentAssertions;
using LinqToMongoDB.Application.Rules;
using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Application;

public sealed class RewriteRuleTests
{
    [Fact]
    public void MatchHoistingRule_Apply_ReturnsUnchangedIR()
    {
        var rule = new MatchHoistingRule();
        var ir = new QueryIR();
        var result = rule.Apply(ir);
        result.Should().BeSameAs(ir);
    }

    [Fact]
    public void ProjectCollapsingRule_Apply_ReturnsUnchangedIR()
    {
        var rule = new ProjectCollapsingRule();
        var ir = new QueryIR();
        var result = rule.Apply(ir);
        result.Should().BeSameAs(ir);
    }

    [Fact]
    public void LimitSkipOrderRule_Apply_ReturnsUnchangedIR()
    {
        var rule = new LimitSkipOrderRule();
        var ir = new QueryIR();
        var result = rule.Apply(ir);
        result.Should().BeSameAs(ir);
    }

    [Fact]
    public void MatchHoistingRule_Apply_WithFilter_ReturnsIRWithFilter()
    {
        var rule = new MatchHoistingRule();
        var filter = new EqualNode(new FieldReference("name"), new ConstantValue("x", typeof(string)));
        var ir = new QueryIR(filter: filter);
        var result = rule.Apply(ir);
        result.Filter.Should().BeSameAs(filter);
    }
}
