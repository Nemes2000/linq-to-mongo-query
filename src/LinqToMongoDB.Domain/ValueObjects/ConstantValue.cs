namespace LinqToMongoDB.Domain.ValueObjects;

/// <summary>
/// A typed constant extracted from a LINQ ConstantExpression.
/// PII risk: RawValue may contain consumer predicate literals (email addresses, IDs, names).
/// Never logged or persisted. ToString() returns redacted form by default.
/// </summary>
public sealed class ConstantValue
{
    public object? RawValue { get; }
    public Type ValueType { get; }

    private readonly bool _includeValuesInDiagnostics;

    public ConstantValue(object? rawValue, Type valueType, bool includeValuesInDiagnostics = false)
    {
        RawValue = rawValue;
        ValueType = valueType ?? throw new ArgumentNullException(nameof(valueType));
        _includeValuesInDiagnostics = includeValuesInDiagnostics;
    }

    /// <summary>
    /// Returns "&lt;redacted&gt;" unless IncludeValuesInDiagnostics was true at construction.
    /// Never expose raw predicate values in default configuration.
    /// </summary>
    public override string ToString() =>
        _includeValuesInDiagnostics ? (RawValue?.ToString() ?? "null") : "<redacted>";
}
