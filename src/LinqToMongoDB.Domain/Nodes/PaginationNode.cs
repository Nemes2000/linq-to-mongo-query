namespace LinqToMongoDB.Domain.Nodes;

public sealed class PaginationNode
{
    public int Limit { get; }
    public int Skip { get; }

    public PaginationNode(int limit = 0, int skip = 0)
    {
        if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be >= 0.");
        if (skip < 0) throw new ArgumentOutOfRangeException(nameof(skip), "Skip must be >= 0.");
        Limit = limit;
        Skip = skip;
    }
}
