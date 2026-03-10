namespace LinqToMongoDB.Domain.Nodes;

public enum TerminalKind
{
    ToList,
    First,
    FirstOrDefault,
    Single,
    SingleOrDefault,
    Count,
    LongCount,
    Any,
    Distinct
}
