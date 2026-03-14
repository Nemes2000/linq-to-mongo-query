using FluentAssertions;
using LinqToMongoDB.IntegrationTests.Models;
using MongoDB.Driver;
using Xunit;

namespace LinqToMongoDB.IntegrationTests;

[Collection("Mongo")]
public sealed class ToListAsyncIntegrationTests : IntegrationTestBase
{
    private readonly MongoFixture _mongo;

    public ToListAsyncIntegrationTests(MongoFixture mongo) : base(mongo) => _mongo = mongo;

    private async Task<IMongoCollection<OrderDocument>> SeedAsync(params OrderDocument[] docs)
    {
        var col = _mongo.GetCollection<OrderDocument>();
        if (docs.Length > 0)
            await col.InsertManyAsync(docs);
        return col;
    }

    [SkippableFact]
    public async Task ToListAsync_NoFilter_ReturnsAllDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 10 },
            new OrderDocument { Status = "cancelled", Amount = 20 });

        var result = await col.AsLinqQueryable().ToListAsync();

        result.Should().HaveCount(2);
    }

    [SkippableFact]
    public async Task ToListAsync_WithEqualityFilter_ReturnsMatchingDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 100 },
            new OrderDocument { Status = "pending", Amount = 50 },
            new OrderDocument { Status = "active", Amount = 75 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .ToListAsync();

        result.Should().HaveCount(2);
        result.Should().OnlyContain(o => o.Status == "active");
    }

    [SkippableFact]
    public async Task ToListAsync_WithGreaterThanFilter_ReturnsMatchingDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 10 },
            new OrderDocument { Amount = 50 },
            new OrderDocument { Amount = 200 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Amount > 49)
            .ToListAsync();

        result.Should().HaveCount(2);
        result.Should().OnlyContain(o => o.Amount > 49);
    }

    [SkippableFact]
    public async Task ToListAsync_WithAndFilter_ReturnsCorrectDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 100 },
            new OrderDocument { Status = "active", Amount = 10 },
            new OrderDocument { Status = "pending", Amount = 100 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active" && o.Amount > 50)
            .ToListAsync();

        result.Should().HaveCount(1);
        result[0].Amount.Should().Be(100);
    }

    [SkippableFact]
    public async Task ToListAsync_WithOrFilter_ReturnsCorrectDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "cancelled" },
            new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active" || o.Status == "cancelled")
            .ToListAsync();

        result.Should().HaveCount(2);
    }

    [SkippableFact]
    public async Task ToListAsync_WithOrderBy_ReturnsDocumentsInOrder()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 30 },
            new OrderDocument { Amount = 10 },
            new OrderDocument { Amount = 20 });

        var result = await col.AsLinqQueryable()
            .OrderBy(o => o.Amount)
            .ToListAsync();

        result.Should().HaveCount(3);
        result.Select(o => o.Amount).Should().BeInAscendingOrder();
    }

    [SkippableFact]
    public async Task ToListAsync_WithOrderByDescending_ReturnsDocumentsInDescendingOrder()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 10 },
            new OrderDocument { Amount = 30 },
            new OrderDocument { Amount = 20 });

        var result = await col.AsLinqQueryable()
            .OrderByDescending(o => o.Amount)
            .ToListAsync();

        result.Select(o => o.Amount).Should().BeInDescendingOrder();
    }

    [SkippableFact]
    public async Task ToListAsync_WithTake_LimitsResults()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 1 },
            new OrderDocument { Amount = 2 },
            new OrderDocument { Amount = 3 },
            new OrderDocument { Amount = 4 },
            new OrderDocument { Amount = 5 });

        var result = await col.AsLinqQueryable()
            .OrderBy(o => o.Amount)
            .Take(3)
            .ToListAsync();

        result.Should().HaveCount(3);
    }

    [SkippableFact]
    public async Task ToListAsync_WithSkipAndTake_ReturnsCorrectPage()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 1 },
            new OrderDocument { Amount = 2 },
            new OrderDocument { Amount = 3 },
            new OrderDocument { Amount = 4 },
            new OrderDocument { Amount = 5 });

        var result = await col.AsLinqQueryable()
            .OrderBy(o => o.Amount)
            .Skip(2)
            .Take(2)
            .ToListAsync();

        result.Should().HaveCount(2);
        result[0].Amount.Should().Be(3);
        result[1].Amount.Should().Be(4);
    }

    [SkippableFact]
    public async Task ToListAsync_WithStringContains_ReturnsMatchingDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Description = "MongoDB integration test" },
            new OrderDocument { Description = "Unrelated record" },
            new OrderDocument { Description = "Another MongoDB doc" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Description.Contains("MongoDB"))
            .ToListAsync();

        result.Should().HaveCount(2);
    }

    [SkippableFact]
    public async Task ToListAsync_EmptyCollection_ReturnsEmpty()
    {
        var col = _mongo.GetCollection<OrderDocument>();

        var result = await col.AsLinqQueryable().ToListAsync();

        result.Should().BeEmpty();
    }

    /// <summary>
    /// Regression: decimal fields stored as Decimal128 must sort numerically, not
    /// lexicographically. Without [BsonRepresentation(BsonType.Decimal128)], the
    /// driver stores decimals as strings and "100" sorts before "29" alphabetically.
    /// </summary>
    [SkippableFact]
    public async Task ToListAsync_WithOrderBy_SortsDecimalNumerically()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 100 },
            new OrderDocument { Amount = 29 },
            new OrderDocument { Amount = 400 });

        var result = await col.AsLinqQueryable()
            .OrderBy(o => o.Amount)
            .ToListAsync();

        result.Select(o => o.Amount).Should().BeEquivalentTo(
            new[] { 29m, 100m, 400m },
            opts => opts.WithStrictOrdering());
    }

    /// <summary>
    /// Regression: compound range filter (>= x && <= y) on a Decimal128 field must
    /// return matching documents. If the field is not stored as Decimal128, the
    /// BsonValue comparison type mismatches and returns empty results.
    /// </summary>
    [SkippableFact]
    public async Task ToListAsync_WithCompoundRangeFilter_ReturnsMatchingDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 10 },
            new OrderDocument { Amount = 50 },
            new OrderDocument { Amount = 100 },
            new OrderDocument { Amount = 200 },
            new OrderDocument { Amount = 500 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Amount >= 50 && o.Amount <= 200)
            .OrderBy(o => o.Amount)
            .ToListAsync();

        result.Should().HaveCount(3);
        result.Select(o => o.Amount).Should().BeEquivalentTo(
            new[] { 50m, 100m, 200m },
            opts => opts.WithStrictOrdering());
    }

    [SkippableFact]
    public async Task ToListAsync_WithNotFilter_ExcludesMatches()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "cancelled" },
            new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => !(o.Status == "cancelled"))
            .ToListAsync();

        result.Should().HaveCount(2);
        result.Should().NotContain(o => o.Status == "cancelled");
    }
}
