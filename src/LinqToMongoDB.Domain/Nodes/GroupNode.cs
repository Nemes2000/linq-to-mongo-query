using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Domain.Nodes;

public enum AccumulatorKind
{
    Count,
    Sum,
    Min,
    Max,
    Average
}

public sealed class AccumulatorNode
{
    public AccumulatorKind Kind { get; }
    public FieldReference? Field { get; }

    public AccumulatorNode(AccumulatorKind kind, FieldReference? field = null)
    {
        Kind = kind;
        Field = field;
    }
}

public sealed class GroupNode
{
    public FieldReference Key { get; }
    public IReadOnlyList<AccumulatorNode> Accumulators { get; }

    public GroupNode(FieldReference key, IReadOnlyList<AccumulatorNode> accumulators)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Accumulators = accumulators ?? throw new ArgumentNullException(nameof(accumulators));
    }

    public bool HasSingleKey() => true; // v1: only single-key group supported
}
