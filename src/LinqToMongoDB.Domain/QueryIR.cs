using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;

namespace LinqToMongoDB.Domain;

/// <summary>
/// Aggregate root representing the complete intermediate representation of a LINQ query.
/// Immutable after the visitor seals it (IsImmutable = true).
/// All With* methods return a new QueryIR instance — this object is never mutated.
/// </summary>
public sealed class QueryIR
{
    public FilterNode? Filter { get; }
    public ProjectionNode? Projection { get; }
    public IReadOnlyList<SortNode> Sorts { get; }
    public PaginationNode? Pagination { get; }
    public GroupNode? Group { get; }
    public TerminalKind Terminal { get; }
    public bool IsImmutable { get; private set; }

    public QueryIR(
        FilterNode? filter = null,
        ProjectionNode? projection = null,
        IReadOnlyList<SortNode>? sorts = null,
        PaginationNode? pagination = null,
        GroupNode? group = null,
        TerminalKind terminal = TerminalKind.ToList,
        bool isImmutable = false)
    {
        Filter = filter;
        Projection = projection;
        Sorts = sorts ?? Array.Empty<SortNode>();
        Pagination = pagination;
        Group = group;
        Terminal = terminal;
        IsImmutable = isImmutable;
    }

    public void Seal()
    {
        IsImmutable = true;
    }

    public QueryIR WithFilter(FilterNode filter)
    {
        GuardMutable();
        return new QueryIR(filter, Projection, Sorts, Pagination, Group, Terminal);
    }

    public QueryIR WithProjection(ProjectionNode projection)
    {
        GuardMutable();
        return new QueryIR(Filter, projection, Sorts, Pagination, Group, Terminal);
    }

    public QueryIR WithSort(SortNode sort)
    {
        GuardMutable();
        var newSorts = new List<SortNode>(Sorts) { sort };
        return new QueryIR(Filter, Projection, newSorts, Pagination, Group, Terminal);
    }

    public QueryIR WithPagination(PaginationNode pagination)
    {
        GuardMutable();
        return new QueryIR(Filter, Projection, Sorts, pagination, Group, Terminal);
    }

    public QueryIR WithGroup(GroupNode group)
    {
        GuardMutable();
        return new QueryIR(Filter, Projection, Sorts, Pagination, group, Terminal);
    }

    public QueryIR WithTerminal(TerminalKind terminal)
    {
        GuardMutable();
        return new QueryIR(Filter, Projection, Sorts, Pagination, Group, terminal);
    }

    private void GuardMutable()
    {
        if (IsImmutable)
            throw new InvalidOperationException(
                "QueryIR is sealed (IsImmutable=true). With* methods are not permitted after the expression visitor completes.");
    }
}
