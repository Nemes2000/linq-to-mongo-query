using LinqToMongoDB.Application.Services;
using LinqToMongoDB.Infrastructure.Builders;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LinqToMongoDB.Infrastructure.Executors;

public sealed class AggregateExecutor<TDocument, TResult>
{
    private readonly PipelineStageBuilder<TDocument> _pipelineBuilder = new();

    public async Task<List<TResult>> ExecuteAsync(
        QueryPlan plan,
        IMongoCollection<TDocument> collection,
        CancellationToken ct)
    {
        if (plan is null) throw new ArgumentNullException(nameof(plan));
        if (collection is null) throw new ArgumentNullException(nameof(collection));

        var stages = _pipelineBuilder.Build(plan.RewrittenIr);
        var bsonPipeline = PipelineDefinition<TDocument, BsonDocument>.Create(stages);

        using var cursor = await collection.AggregateAsync(bsonPipeline, cancellationToken: ct).ConfigureAwait(false);
        var bsonResults = await cursor.ToListAsync(ct).ConfigureAwait(false);

        return bsonResults
            .Select(doc => BsonSerializer.Deserialize<TResult>(doc))
            .ToList();
    }
}
