namespace LinqToMongoDB.Domain.ValueObjects;

public sealed class LinqToMongoDbOptions
{
    public static readonly LinqToMongoDbOptions Default = new();

    public int TranslationTimeoutMs { get; init; } = 500;
    public int MaxExpressionDepth { get; init; } = 64;
    public bool IncludeValuesInDiagnostics { get; init; } = false;
    public ILinqToMongoDbDiagnostics? DiagnosticsSink { get; init; }
}
