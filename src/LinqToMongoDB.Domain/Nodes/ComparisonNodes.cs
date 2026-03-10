using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Domain.Nodes;

public sealed class EqualNode : FilterNode
{
    public override string NodeType => "Equal";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public EqualNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class NotEqualNode : FilterNode
{
    public override string NodeType => "NotEqual";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public NotEqualNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class GreaterThanNode : FilterNode
{
    public override string NodeType => "GreaterThan";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public GreaterThanNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class LessThanNode : FilterNode
{
    public override string NodeType => "LessThan";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public LessThanNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class GreaterThanOrEqualNode : FilterNode
{
    public override string NodeType => "GreaterThanOrEqual";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public GreaterThanOrEqualNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class LessThanOrEqualNode : FilterNode
{
    public override string NodeType => "LessThanOrEqual";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public LessThanOrEqualNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}
