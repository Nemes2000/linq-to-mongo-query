using FluentAssertions;
using LinqToMongoDB.IntegrationTests.Models;
using MongoDB.Driver;
using Xunit;

namespace LinqToMongoDB.IntegrationTests;

/// <summary>
/// Tests MongoTranslator static escape hatch — translates without executing,
/// then applies the produced FilterDefinition directly via the driver to verify correctness.
/// </summary>
[Collection("Mongo")]
public sealed class MongoTranslatorIntegrationTests : IntegrationTestBase
{
    private readonly MongoFixture _mongo;

    public MongoTranslatorIntegrationTests(MongoFixture mongo) : base(mongo) => _mongo = mongo;

    private async Task<IMongoCollection<OrderDocument>> SeedAsync(params OrderDocument[] docs)
    {
        var col = _mongo.GetCollection<OrderDocument>();
        if (docs.Length > 0)
            await col.InsertManyAsync(docs);
        return col;
    }

    [SkippableFact]
    public async Task Filter_SimplePredicate_DriverReturnsCorrectDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 100 },
            new OrderDocument { Status = "pending", Amount = 50 });

        var filter = MongoTranslator.Filter<OrderDocument>(o => o.Status == "active");

        var results = await col.Find(filter).ToListAsync();

        results.Should().HaveCount(1);
        results[0].Status.Should().Be("active");
    }

    [SkippableFact]
    public async Task Filter_RangeFilter_DriverReturnsMatchingDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 10 },
            new OrderDocument { Amount = 100 },
            new OrderDocument { Amount = 200 });

        var filter = MongoTranslator.Filter<OrderDocument>(o => o.Amount >= 100);

        var results = await col.Find(filter).ToListAsync();

        results.Should().HaveCount(2);
        results.Should().OnlyContain(o => o.Amount >= 100);
    }

    [SkippableFact]
    public async Task Filter_CapturedVariable_DriverReturnsCorrectDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "pending" });

        string target = "pending";
        var filter = MongoTranslator.Filter<OrderDocument>(o => o.Status == target);

        var results = await col.Find(filter).ToListAsync();

        results.Should().HaveCount(1);
        results[0].Status.Should().Be("pending");
    }

    [SkippableFact]
    public void Pipeline_SimpleQuery_ReturnsBsonStages()
    {
        var queryable = new List<OrderDocument>().AsQueryable()
            .Where(o => o.Status == "active")
            .OrderBy(o => o.Amount)
            .Take(10);

        var stages = MongoTranslator.Pipeline<OrderDocument, OrderDocument>(queryable);

        stages.Should().NotBeEmpty();
        stages.Should().Contain(s => s.Contains("$match"));
        stages.Should().Contain(s => s.Contains("$sort"));
        stages.Should().Contain(s => s.Contains("$limit"));
    }

    [SkippableFact]
    public void Explain_FindQuery_ReturnsCorrectStrategy()
    {
        var queryable = new List<OrderDocument>().AsQueryable()
            .Where(o => o.Amount > 0)
            .OrderBy(o => o.CreatedAt);

        var plan = MongoTranslator.Explain(queryable);

        plan.Strategy.Should().Be(LinqToMongoDB.Application.Services.ExecutionStrategy.Find);
        plan.RewrittenIr.Filter.Should().NotBeNull();
        plan.RewrittenIr.Sorts.Should().HaveCount(1);
    }
}
