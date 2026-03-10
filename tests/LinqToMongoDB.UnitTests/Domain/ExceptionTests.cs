using FluentAssertions;
using LinqToMongoDB.Domain.Exceptions;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class ExceptionTests
{
    [Fact]
    public void LinqTranslationException_SetsExpressionNodeType()
    {
        var ex = new LinqTranslationException("MethodCallExpression", "test message");
        ex.ExpressionNodeType.Should().Be("MethodCallExpression");
        ex.Message.Should().Be("test message");
    }

    [Fact]
    public void NotSupportedLinqOperatorException_SetsOperatorNameAndPlannedVersion()
    {
        var ex = new NotSupportedLinqOperatorException("Join", "v2");
        ex.OperatorName.Should().Be("Join");
        ex.PlannedVersion.Should().Be("v2");
        ex.Message.Should().Contain("Join");
        ex.Message.Should().Contain("v2");
    }

    [Fact]
    public void NotSupportedLinqOperatorException_IsLinqTranslationException()
    {
        var ex = new NotSupportedLinqOperatorException("GroupBy", "v2");
        ex.Should().BeAssignableTo<LinqTranslationException>();
    }
}
