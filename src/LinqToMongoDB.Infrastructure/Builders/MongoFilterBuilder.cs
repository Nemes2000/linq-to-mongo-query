using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using LinqToMongoDB.Domain.ValueObjects;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Builders;

public sealed class MongoFilterBuilder<T>
{
    private static readonly FilterDefinitionBuilder<T> _mongoBuilders = new();

    public FilterDefinition<T> Build(FilterNode? node)
    {
        if (node is null)
            return Builders<T>.Filter.Empty;

        return node switch
        {
            EqualNode eq => BuildEqual(eq),
            NotEqualNode ne => BuildNotEqual(ne),
            GreaterThanNode gt => BuildGreaterThan(gt),
            LessThanNode lt => BuildLessThan(lt),
            GreaterThanOrEqualNode gte => BuildGreaterThanOrEqual(gte),
            LessThanOrEqualNode lte => BuildLessThanOrEqual(lte),
            AndNode and => BuildAnd(and),
            OrNode or => BuildOr(or),
            NotNode not => BuildNot(not),
            InNode inn => BuildIn(inn),
            ContainsNode contains => BuildContains(contains),
            RegexNode regex => BuildRegex(regex),
            _ => throw new LinqTranslationException(
                "UnknownFilterNode",
                $"FilterNode type '{node.GetType().Name}' has no MongoDB mapping.")
        };
    }

    private FilterDefinition<T> BuildEqual(EqualNode node) =>
        Builders<T>.Filter.Eq(node.Field.Path, node.Value.RawValue);

    private FilterDefinition<T> BuildNotEqual(NotEqualNode node) =>
        Builders<T>.Filter.Ne(node.Field.Path, node.Value.RawValue);

    private FilterDefinition<T> BuildGreaterThan(GreaterThanNode node) =>
        Builders<T>.Filter.Gt(node.Field.Path, BsonValue.Create(node.Value.RawValue));

    private FilterDefinition<T> BuildLessThan(LessThanNode node) =>
        Builders<T>.Filter.Lt(node.Field.Path, BsonValue.Create(node.Value.RawValue));

    private FilterDefinition<T> BuildGreaterThanOrEqual(GreaterThanOrEqualNode node) =>
        Builders<T>.Filter.Gte(node.Field.Path, BsonValue.Create(node.Value.RawValue));

    private FilterDefinition<T> BuildLessThanOrEqual(LessThanOrEqualNode node) =>
        Builders<T>.Filter.Lte(node.Field.Path, BsonValue.Create(node.Value.RawValue));

    private FilterDefinition<T> BuildAnd(AndNode node) =>
        Builders<T>.Filter.And(Build(node.Left), Build(node.Right));

    private FilterDefinition<T> BuildOr(OrNode node) =>
        Builders<T>.Filter.Or(Build(node.Left), Build(node.Right));

    private FilterDefinition<T> BuildNot(NotNode node) =>
        Builders<T>.Filter.Not(Build(node.Operand));

    private FilterDefinition<T> BuildIn(InNode node)
    {
        var values = node.Values.Select(v => v.RawValue);
        return Builders<T>.Filter.In(node.Field.Path, values);
    }

    private FilterDefinition<T> BuildContains(ContainsNode node) =>
        Builders<T>.Filter.Regex(node.Field.Path, new BsonRegularExpression(node.Value.RawValue?.ToString() ?? string.Empty, "i"));

    private FilterDefinition<T> BuildRegex(RegexNode node) =>
        Builders<T>.Filter.Regex(node.Field.Path, new BsonRegularExpression(node.Pattern, node.Options));
}
