using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Domain.Nodes;

public enum SortDirection
{
    Ascending,
    Descending
}

public sealed class SortNode
{
    public FieldReference Field { get; }
    public SortDirection Direction { get; }

    public SortNode(FieldReference field, SortDirection direction)
    {
        Field = field ?? throw new ArgumentNullException(nameof(field));
        Direction = direction;
    }
}
