using FluentAssertions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using Xunit;

namespace LinqToMongoDB.UnitTests.Domain;

public sealed class FilterNodeTests
{
    private static FieldReference Field(string path) => new(path);
    private static ConstantValue Val(object v) => new(v, v.GetType());

    [Fact]
    public void EqualNode_NodeType_IsEqual()
    {
        var node = new EqualNode(Field("name"), Val("Alice"));
        node.NodeType.Should().Be("Equal");
        node.Field.Path.Should().Be("name");
    }

    [Fact]
    public void NotEqualNode_NodeType_IsNotEqual()
    {
        var node = new NotEqualNode(Field("age"), Val(30));
        node.NodeType.Should().Be("NotEqual");
    }

    [Fact]
    public void GreaterThanNode_NodeType_IsGreaterThan()
    {
        var node = new GreaterThanNode(Field("age"), Val(18));
        node.NodeType.Should().Be("GreaterThan");
    }

    [Fact]
    public void LessThanNode_NodeType_IsLessThan()
    {
        var node = new LessThanNode(Field("price"), Val(100.0));
        node.NodeType.Should().Be("LessThan");
    }

    [Fact]
    public void GreaterThanOrEqualNode_NodeType_IsGreaterThanOrEqual()
    {
        var node = new GreaterThanOrEqualNode(Field("score"), Val(0));
        node.NodeType.Should().Be("GreaterThanOrEqual");
    }

    [Fact]
    public void LessThanOrEqualNode_NodeType_IsLessThanOrEqual()
    {
        var node = new LessThanOrEqualNode(Field("score"), Val(100));
        node.NodeType.Should().Be("LessThanOrEqual");
    }

    [Fact]
    public void AndNode_NodeType_IsAnd_AndHoldsChildren()
    {
        var left = new EqualNode(Field("a"), Val(1));
        var right = new EqualNode(Field("b"), Val(2));
        var and = new AndNode(left, right);

        and.NodeType.Should().Be("And");
        and.Left.Should().BeSameAs(left);
        and.Right.Should().BeSameAs(right);
    }

    [Fact]
    public void OrNode_NodeType_IsOr_AndHoldsChildren()
    {
        var left = new EqualNode(Field("a"), Val(1));
        var right = new EqualNode(Field("b"), Val(2));
        var or = new OrNode(left, right);

        or.NodeType.Should().Be("Or");
        or.Left.Should().BeSameAs(left);
        or.Right.Should().BeSameAs(right);
    }

    [Fact]
    public void NotNode_NodeType_IsNot_AndHoldsOperand()
    {
        var operand = new EqualNode(Field("active"), Val(true));
        var not = new NotNode(operand);

        not.NodeType.Should().Be("Not");
        not.Operand.Should().BeSameAs(operand);
    }

    [Fact]
    public void InNode_NodeType_IsIn_AndHoldsValues()
    {
        var values = new[] { Val("a"), Val("b"), Val("c") };
        var node = new InNode(Field("status"), values);

        node.NodeType.Should().Be("In");
        node.Values.Should().HaveCount(3);
    }

    [Fact]
    public void InNode_EmptyValues_ThrowsArgumentException()
    {
        var act = () => new InNode(Field("x"), Array.Empty<ConstantValue>());
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ContainsNode_NodeType_IsContains()
    {
        var node = new ContainsNode(Field("tags"), Val("mongodb"));
        node.NodeType.Should().Be("Contains");
    }

    [Fact]
    public void RegexNode_NodeType_IsRegex_AndHoldsPatternAndOptions()
    {
        var node = new RegexNode(Field("name"), "^alice", "i");
        node.NodeType.Should().Be("Regex");
        node.Pattern.Should().Be("^alice");
        node.Options.Should().Be("i");
    }

    [Fact]
    public void EqualNode_NullField_ThrowsArgumentNullException()
    {
        var act = () => new EqualNode(null!, Val("x"));
        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void AndNode_NullLeft_ThrowsArgumentNullException()
    {
        var act = () => new AndNode(null!, new EqualNode(Field("x"), Val(1)));
        act.Should().Throw<ArgumentNullException>();
    }
}
