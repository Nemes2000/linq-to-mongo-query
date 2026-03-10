namespace LinqToMongoDB.Domain.Nodes;

public sealed class AndNode : FilterNode
{
    public override string NodeType => "And";
    public FilterNode Left { get; }
    public FilterNode Right { get; }

    public AndNode(FilterNode left, FilterNode right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }
}

public sealed class OrNode : FilterNode
{
    public override string NodeType => "Or";
    public FilterNode Left { get; }
    public FilterNode Right { get; }

    public OrNode(FilterNode left, FilterNode right)
    {
        Left = left ?? throw new ArgumentNullException(nameof(left));
        Right = right ?? throw new ArgumentNullException(nameof(right));
    }
}

public sealed class NotNode : FilterNode
{
    public override string NodeType => "Not";
    public FilterNode Operand { get; }

    public NotNode(FilterNode operand)
    {
        Operand = operand ?? throw new ArgumentNullException(nameof(operand));
    }
}
