namespace LinqToMongoDB.Domain.ValueObjects;

public interface ILinqToMongoDbDiagnostics
{
    void OnQueryTranslated(DiagnosticsPayload payload);
    void OnQueryExecuted(DiagnosticsPayload payload, Exception? executionException);
}
