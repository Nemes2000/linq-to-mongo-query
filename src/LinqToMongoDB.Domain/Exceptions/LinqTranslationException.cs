namespace LinqToMongoDB.Domain.Exceptions;

public class LinqTranslationException : Exception
{
    public string ExpressionNodeType { get; }

    public LinqTranslationException(string expressionNodeType, string message)
        : base(message)
    {
        ExpressionNodeType = expressionNodeType ?? throw new ArgumentNullException(nameof(expressionNodeType));
    }

    public LinqTranslationException(string expressionNodeType, string message, Exception innerException)
        : base(message, innerException)
    {
        ExpressionNodeType = expressionNodeType ?? throw new ArgumentNullException(nameof(expressionNodeType));
    }
}
