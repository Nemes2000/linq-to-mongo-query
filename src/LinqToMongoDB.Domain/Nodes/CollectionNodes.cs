using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Domain.Nodes;

public sealed class InNode : FilterNode
{
    public override string NodeType => "In";
    public FieldReference Field { get; }
    public IReadOnlyList<ConstantValue> Values { get; }

    public InNode(FieldReference field, IReadOnlyList<ConstantValue> values)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Values = values ?? throw new ArgumentNullException(nameof(values));
        if (values.Count == 0)
            throw new ArgumentException("InNode must have at least one value.", nameof(values));
    }
}

public sealed class ContainsNode : FilterNode
{
    public override string NodeType => "Contains";
    public FieldReference Field { get; }
    public ConstantValue Value { get; }

    public ContainsNode(FieldReference field, ConstantValue value)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Value = value ?? throw new ArgumentNullException(nameof(value));
    }
}

public sealed class RegexNode : FilterNode
{
    public override string NodeType => "Regex";
    public FieldReference Field { get; }
    public string Pattern { get; }
    public string Options { get; }

    public RegexNode(FieldReference field, string pattern, string options = "")
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Pattern = pattern ?? throw new ArgumentNullException(nameof(pattern));
        Options = options ?? string.Empty;
    }
}
