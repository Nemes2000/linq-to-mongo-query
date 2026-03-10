namespace LinqToMongoDB.Domain.Exceptions;

public sealed class NotSupportedLinqOperatorException : LinqTranslationException
{
    public string OperatorName { get; }
    public string PlannedVersion { get; }

    public NotSupportedLinqOperatorException(string operatorName, string plannedVersion)
        : base(
            "NotSupportedLinqOperator",
            $"LINQ operator '{operatorName}' is not supported in LinqToMongoDB v1. Planned for {plannedVersion}.")
    {
        OperatorName = operatorName ?? throw new ArgumentNullException(nameof(operatorName));
        PlannedVersion = plannedVersion ?? throw new ArgumentNullException(nameof(plannedVersion));
    }
}
