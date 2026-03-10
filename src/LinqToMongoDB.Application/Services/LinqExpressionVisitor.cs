using System.Linq.Expressions;
using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;

namespace LinqToMongoDB.Application.Services;

/// <summary>
/// Traverses a LINQ expression tree depth-first and produces an immutable QueryIR.
/// Enforces MaxExpressionDepth and TranslationTimeoutMs via the caller-supplied CancellationToken.
/// </summary>
public sealed class LinqExpressionVisitor
{
    private static readonly HashSet<string> _unsupportedOperators = new HashSet<string>(StringComparer.Ordinal)
    {
        "Join", "GroupJoin", "SelectMany", "Zip", "Intersect", "Union", "Except",
        "Aggregate", "ThenBy", "ThenByDescending"
    };

    private static readonly HashSet<string> _supportedStringMethods = new HashSet<string>(StringComparer.Ordinal)
    {
        "Contains", "StartsWith", "EndsWith"
    };

    public QueryIR Visit(Expression expression, LinqToMongoDbOptions options, CancellationToken cancellationToken = default)
    {
        if (expression is null) throw new ArgumentNullException(nameof(expression));
        if (options is null) throw new ArgumentNullException(nameof(options));

        int depth = MeasureDepth(expression);
        if (depth > options.MaxExpressionDepth)
        {
            throw new LinqTranslationException(
                "ExpressionDepthExceeded",
                $"Expression depth {depth} exceeds MaxExpressionDepth {options.MaxExpressionDepth}.");
        }

        var ir = new QueryIR();
        ir = VisitExpression(expression, ir, options, cancellationToken);
        ir.Seal();
        return ir;
    }

    private QueryIR VisitExpression(Expression expression, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return expression switch
        {
            MethodCallExpression mce => VisitMethodCallOnQueryable(mce, ir, options, ct),
            LambdaExpression lambda => VisitLambda(lambda, ir, options, ct),
            _ => ir
        };
    }

    private QueryIR VisitMethodCallOnQueryable(MethodCallExpression node, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        string methodName = node.Method.Name;

        if (_unsupportedOperators.Contains(methodName))
            throw new NotSupportedLinqOperatorException(methodName, "v2");

        // Process outer method first (recursive: innermost first)
        if (node.Arguments.Count > 0 && node.Arguments[0] is MethodCallExpression innerCall)
            ir = VisitMethodCallOnQueryable(innerCall, ir, options, ct);

        return methodName switch
        {
            "Where" => VisitWhere(node, ir, options, ct),
            "OrderBy" => VisitOrderBy(node, ir, SortDirection.Ascending, options, ct),
            "OrderByDescending" => VisitOrderBy(node, ir, SortDirection.Descending, options, ct),
            "ThenBy" => VisitOrderBy(node, ir, SortDirection.Ascending, options, ct),
            "ThenByDescending" => VisitOrderBy(node, ir, SortDirection.Descending, options, ct),
            "Take" => VisitTake(node, ir),
            "Skip" => VisitSkip(node, ir),
            "Select" => VisitSelect(node, ir, options, ct),
            "GroupBy" => VisitGroupBy(node, ir, options, ct),
            "Distinct" => ir.WithTerminal(TerminalKind.Distinct),
            _ => ir
        };
    }

    private QueryIR VisitWhere(MethodCallExpression node, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        var predicate = ExtractLambda(node, 1);
        var filter = VisitBinaryOrMethod(predicate.Body, options, ct);
        return ir.WithFilter(filter);
    }

    private QueryIR VisitOrderBy(MethodCallExpression node, QueryIR ir, SortDirection direction, LinqToMongoDbOptions options, CancellationToken ct)
    {
        var keySelector = ExtractLambda(node, 1);
        var field = VisitMember(keySelector.Body);
        return ir.WithSort(new SortNode(field, direction));
    }

    private QueryIR VisitTake(MethodCallExpression node, QueryIR ir)
    {
        int limit = (int)((ConstantExpression)node.Arguments[1]).Value!;
        var pagination = ir.Pagination is null
            ? new PaginationNode(limit, 0)
            : new PaginationNode(limit, ir.Pagination.Skip);
        return ir.WithPagination(pagination);
    }

    private QueryIR VisitSkip(MethodCallExpression node, QueryIR ir)
    {
        int skip = (int)((ConstantExpression)node.Arguments[1]).Value!;
        var pagination = ir.Pagination is null
            ? new PaginationNode(0, skip)
            : new PaginationNode(ir.Pagination.Limit, skip);
        return ir.WithPagination(pagination);
    }

    private QueryIR VisitSelect(MethodCallExpression node, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        var selector = ExtractLambda(node, 1);
        // For simple member selects: x => x.Field → single IncludedField
        if (selector.Body is MemberExpression memberAccess)
        {
            var fieldRef = VisitMember(memberAccess);
            var projection = new ProjectionNode(new[] { fieldRef.Path });
            return ir.WithProjection(projection);
        }
        // Anonymous type / new { } projections are not supported in v1
        return ir;
    }

    private QueryIR VisitGroupBy(MethodCallExpression node, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        var keySelector = ExtractLambda(node, 1);
        var keyField = VisitMember(keySelector.Body);

        // v1: single-key only
        var group = new GroupNode(keyField, Array.Empty<AccumulatorNode>());
        return ir.WithGroup(group);
    }

    private QueryIR VisitLambda(LambdaExpression lambda, QueryIR ir, LinqToMongoDbOptions options, CancellationToken ct)
    {
        var filter = VisitBinaryOrMethod(lambda.Body, options, ct);
        return ir.WithFilter(filter);
    }

    private FilterNode VisitBinaryOrMethod(Expression expr, LinqToMongoDbOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        return expr switch
        {
            BinaryExpression binary => VisitBinary(binary, options, ct),
            MethodCallExpression mce => VisitFilterMethodCall(mce, options),
            UnaryExpression unary when unary.NodeType == ExpressionType.Not =>
                new NotNode(VisitBinaryOrMethod(unary.Operand, options, ct)),
            _ => throw new LinqTranslationException(
                expr.NodeType.ToString(),
                $"Expression node type '{expr.NodeType}' is not supported in LinqToMongoDB v1.")
        };
    }

    internal FilterNode VisitBinary(BinaryExpression node, LinqToMongoDbOptions options, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        switch (node.NodeType)
        {
            case ExpressionType.AndAlso:
                return new AndNode(
                    VisitBinaryOrMethod(node.Left, options, ct),
                    VisitBinaryOrMethod(node.Right, options, ct));
            case ExpressionType.OrElse:
                return new OrNode(
                    VisitBinaryOrMethod(node.Left, options, ct),
                    VisitBinaryOrMethod(node.Right, options, ct));
        }

        var field = VisitMember(node.Left);
        var value = VisitConstant(node.Right, options);

        return node.NodeType switch
        {
            ExpressionType.Equal => new EqualNode(field, value),
            ExpressionType.NotEqual => new NotEqualNode(field, value),
            ExpressionType.GreaterThan => new GreaterThanNode(field, value),
            ExpressionType.LessThan => new LessThanNode(field, value),
            ExpressionType.GreaterThanOrEqual => new GreaterThanOrEqualNode(field, value),
            ExpressionType.LessThanOrEqual => new LessThanOrEqualNode(field, value),
            _ => throw new LinqTranslationException(
                node.NodeType.ToString(),
                $"Binary operator '{node.NodeType}' is not supported in LinqToMongoDB v1.")
        };
    }

    private FilterNode VisitFilterMethodCall(MethodCallExpression node, LinqToMongoDbOptions options)
    {
        string methodName = node.Method.Name;

        if (!_supportedStringMethods.Contains(methodName))
        {
            if (_unsupportedOperators.Contains(methodName))
                throw new NotSupportedLinqOperatorException(methodName, "v2");

            throw new LinqTranslationException(
                "MethodCallExpression",
                $"Method '{methodName}' is not supported in LinqToMongoDB v1.");
        }

        // string.Contains(value), string.StartsWith(value), string.EndsWith(value)
        // node.Object = the member expression (x.Name), node.Arguments[0] = the constant
        var field = VisitMember(node.Object!);
        var value = VisitConstant(node.Arguments[0], options);
        string rawValue = value.RawValue?.ToString() ?? string.Empty;

        string pattern = methodName switch
        {
            "Contains" => rawValue,
            "StartsWith" => $"^{System.Text.RegularExpressions.Regex.Escape(rawValue)}",
            "EndsWith" => $"{System.Text.RegularExpressions.Regex.Escape(rawValue)}$",
            _ => rawValue
        };

        return new RegexNode(field, pattern, "i");
    }

    internal FieldReference VisitMember(Expression expr)
    {
        if (expr is MemberExpression member)
        {
            // Handle nested member access: x.Address.City
            string path = BuildMemberPath(member);
            return new FieldReference(path);
        }

        // Handle Convert(member) — e.g., boxing to object in some expression trees
        if (expr is UnaryExpression { NodeType: ExpressionType.Convert } convertMember
            && convertMember.Operand is MemberExpression innerMember)
        {
            string path = BuildMemberPath(innerMember);
            return new FieldReference(path);
        }

        throw new LinqTranslationException(
            "MemberExpression",
            $"Expected a member access expression but got '{expr.NodeType}'.");
    }

    private string BuildMemberPath(MemberExpression member)
    {
        var parts = new Stack<string>();
        Expression? current = member;

        while (current is MemberExpression m)
        {
            parts.Push(m.Member.Name);
            current = m.Expression;
        }

        return string.Join(".", parts);
    }

    internal ConstantValue VisitConstant(Expression expr, LinqToMongoDbOptions options)
    {
        if (expr is ConstantExpression constant)
            return new ConstantValue(constant.Value, constant.Type, options.IncludeValuesInDiagnostics);

        // Handle captured variables (closures): MemberExpression wrapping ConstantExpression
        if (expr is MemberExpression memberExpr)
        {
            var compiled = Expression.Lambda(memberExpr).Compile();
            var value = compiled.DynamicInvoke();
            return new ConstantValue(value, memberExpr.Type, options.IncludeValuesInDiagnostics);
        }

        // Handle implicit numeric conversions: Convert(Constant(50, int), decimal)
        if (expr is UnaryExpression { NodeType: ExpressionType.Convert } convertExpr)
        {
            var compiled = Expression.Lambda(convertExpr).Compile();
            var value = compiled.DynamicInvoke();
            return new ConstantValue(value, convertExpr.Type, options.IncludeValuesInDiagnostics);
        }

        throw new LinqTranslationException(
            "ConstantExpression",
            $"Expected a constant or captured variable but got '{expr.NodeType}'.");
    }

    internal int MeasureDepth(Expression expression)
    {
        int maxDepth = 0;
        MeasureDepthRecursive(expression, 0, ref maxDepth);
        return maxDepth;
    }

    private void MeasureDepthRecursive(Expression? expr, int currentDepth, ref int maxDepth)
    {
        if (expr is null) return;

        currentDepth++;
        if (currentDepth > maxDepth)
            maxDepth = currentDepth;

        switch (expr)
        {
            case BinaryExpression b:
                MeasureDepthRecursive(b.Left, currentDepth, ref maxDepth);
                MeasureDepthRecursive(b.Right, currentDepth, ref maxDepth);
                break;
            case UnaryExpression u:
                MeasureDepthRecursive(u.Operand, currentDepth, ref maxDepth);
                break;
            case MethodCallExpression m:
                foreach (var arg in m.Arguments)
                    MeasureDepthRecursive(arg, currentDepth, ref maxDepth);
                break;
            case LambdaExpression l:
                MeasureDepthRecursive(l.Body, currentDepth, ref maxDepth);
                break;
            case MemberExpression me:
                MeasureDepthRecursive(me.Expression, currentDepth, ref maxDepth);
                break;
        }
    }

    private static LambdaExpression ExtractLambda(MethodCallExpression node, int argIndex)
    {
        var arg = node.Arguments[argIndex];
        return arg is UnaryExpression { NodeType: ExpressionType.Quote } unary
            ? (LambdaExpression)unary.Operand
            : (LambdaExpression)arg;
    }
}
