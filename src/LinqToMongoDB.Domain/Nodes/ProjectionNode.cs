namespace LinqToMongoDB.Domain.Nodes;

public sealed class ComputedField
{
    public string OutputName { get; }
    public string Expression { get; }

    public ComputedField(string outputName, string expression)
    {
        OutputName = outputName ?? throw new ArgumentNullException(nameof(outputName));
        Expression = expression ?? throw new ArgumentNullException(nameof(expression));
    }
}

public sealed class ProjectionNode
{
    public IReadOnlyList<string> IncludedFields { get; }
    public IReadOnlyList<string> ExcludedFields { get; }
    public IReadOnlyList<ComputedField> ComputedFields { get; }

    public ProjectionNode(
        IReadOnlyList<string>? includedFields = null,
        IReadOnlyList<string>? excludedFields = null,
        IReadOnlyList<ComputedField>? computedFields = null)
    {
        IncludedFields = includedFields ?? Array.Empty<string>();
        ExcludedFields = excludedFields ?? Array.Empty<string>();
        ComputedFields = computedFields ?? Array.Empty<ComputedField>();
    }
}
