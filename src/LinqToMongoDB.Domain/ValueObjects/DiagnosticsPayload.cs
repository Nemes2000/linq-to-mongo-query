namespace LinqToMongoDB.Domain.ValueObjects;

public sealed class DiagnosticsPayload
{
    public string ExpressionSummary { get; }
    public string TranslatedQueryJson { get; }
    public string ExecutionStrategy { get; }
    public long TranslationElapsedTicks { get; }
    public long ExecutionElapsedTicks { get; }
    public DateTimeOffset Timestamp { get; }

    public DiagnosticsPayload(
        string expressionSummary,
        string translatedQueryJson,
        string executionStrategy,
        long translationElapsedTicks,
        long executionElapsedTicks,
        DateTimeOffset timestamp)
    {
        ExpressionSummary = expressionSummary ?? string.Empty;
        TranslatedQueryJson = translatedQueryJson ?? string.Empty;
        ExecutionStrategy = executionStrategy ?? string.Empty;
        TranslationElapsedTicks = translationElapsedTicks;
        ExecutionElapsedTicks = executionElapsedTicks;
        Timestamp = timestamp;
    }
}
