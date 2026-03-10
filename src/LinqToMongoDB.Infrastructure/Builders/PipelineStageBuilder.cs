using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Exceptions;
using LinqToMongoDB.Domain.Nodes;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Builders;

public sealed class PipelineStageBuilder<T>
{
    public List<BsonDocument> Build(QueryIR ir)
    {
        if (ir is null) throw new ArgumentNullException(nameof(ir));
        var stages = new List<BsonDocument>();

        // Stage order (from sequence diagram): $match → $sort → $group → $project → $skip → $limit
        if (ir.Filter is not null)
            stages.Add(BuildMatchStage(ir.Filter));

        if (ir.Sorts.Count > 0)
            stages.Add(BuildSortStage(ir.Sorts));

        if (ir.Group is not null)
            stages.Add(BuildGroupStage(ir.Group));

        if (ir.Projection is not null)
            stages.Add(BuildProjectStage(ir.Projection));

        if (ir.Pagination is not null)
        {
            if (ir.Pagination.Skip > 0)
                stages.Add(BuildSkipStage(ir.Pagination.Skip));
            if (ir.Pagination.Limit > 0)
                stages.Add(BuildLimitStage(ir.Pagination.Limit));
        }

        return stages;
    }

    private BsonDocument BuildMatchStage(FilterNode filter)
    {
        var filterDefBuilder = new MongoFilterBuilder<T>();
        var filterDef = filterDefBuilder.Build(filter);
        var rendered = filterDef.Render(BsonSerializer.SerializerRegistry.GetSerializer<T>(), BsonSerializer.SerializerRegistry);
        return new BsonDocument("$match", rendered);
    }

    private BsonDocument BuildSortStage(IReadOnlyList<SortNode> sorts)
    {
        var sortDoc = new BsonDocument();
        foreach (var sort in sorts)
            sortDoc.Add(sort.Field.Path, sort.Direction == LinqToMongoDB.Domain.Nodes.SortDirection.Ascending ? 1 : -1);
        return new BsonDocument("$sort", sortDoc);
    }

    private BsonDocument BuildGroupStage(GroupNode group)
    {
        var groupDoc = new BsonDocument("_id", $"${group.Key.Path}");

        foreach (var accumulator in group.Accumulators)
        {
            BsonDocument accumulatorExpr = accumulator.Kind switch
            {
                AccumulatorKind.Count => new BsonDocument("$sum", 1),
                AccumulatorKind.Sum => new BsonDocument("$sum", $"${accumulator.Field?.Path ?? "_id"}"),
                AccumulatorKind.Min => new BsonDocument("$min", $"${accumulator.Field?.Path ?? "_id"}"),
                AccumulatorKind.Max => new BsonDocument("$max", $"${accumulator.Field?.Path ?? "_id"}"),
                AccumulatorKind.Average => new BsonDocument("$avg", $"${accumulator.Field?.Path ?? "_id"}"),
                _ => throw new LinqTranslationException(
                    "UnknownAccumulatorKind",
                    $"AccumulatorKind '{accumulator.Kind}' has no MongoDB mapping in PipelineStageBuilder.")
            };

            string fieldName = accumulator.Field?.Path?.Replace(".", "_") ?? accumulator.Kind.ToString().ToLowerInvariant();
            groupDoc.Add(fieldName, accumulatorExpr);
        }

        return new BsonDocument("$group", groupDoc);
    }

    private BsonDocument BuildProjectStage(ProjectionNode projection)
    {
        var projectDoc = new BsonDocument();

        foreach (var field in projection.IncludedFields)
            projectDoc.Add(field, 1);

        foreach (var field in projection.ExcludedFields)
            projectDoc.Add(field, 0);

        foreach (var computed in projection.ComputedFields)
            projectDoc.Add(computed.OutputName, computed.Expression);

        return new BsonDocument("$project", projectDoc);
    }

    private BsonDocument BuildSkipStage(int skip) =>
        new BsonDocument("$skip", skip);

    private BsonDocument BuildLimitStage(int limit) =>
        new BsonDocument("$limit", limit);
}
