using FluentAssertions;
using LinqToMongoDB.IntegrationTests.Models;
using MongoDB.Driver;
using Xunit;

namespace LinqToMongoDB.IntegrationTests;

[Collection("Mongo")]
public sealed class ScalarTerminalIntegrationTests : IntegrationTestBase
{
    private readonly MongoFixture _mongo;

    public ScalarTerminalIntegrationTests(MongoFixture mongo) : base(mongo) => _mongo = mongo;

    private async Task<IMongoCollection<OrderDocument>> SeedAsync(params OrderDocument[] docs)
    {
        var col = _mongo.GetCollection<OrderDocument>();
        if (docs.Length > 0)
            await col.InsertManyAsync(docs);
        return col;
    }

    [SkippableFact]
    public async Task CountAsync_WithFilter_ReturnsCorrectCount()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "cancelled" });

        var count = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .CountAsync();

        count.Should().Be(2);
    }

    [SkippableFact]
    public async Task CountAsync_NoFilter_ReturnsTotal()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "a" },
            new OrderDocument { Status = "b" });

        var count = await col.AsLinqQueryable().CountAsync();

        count.Should().Be(2);
    }

    [SkippableFact]
    public async Task AnyAsync_WhenMatches_ReturnsTrue()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .AnyAsync();

        result.Should().BeTrue();
    }

    [SkippableFact]
    public async Task AnyAsync_WhenNoMatches_ReturnsFalse()
    {
        var col = await SeedAsync(new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .AnyAsync();

        result.Should().BeFalse();
    }

    [SkippableFact]
    public async Task FirstOrDefaultAsync_WhenExists_ReturnsFirst()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 100 },
            new OrderDocument { Status = "active", Amount = 200 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .OrderBy(o => o.Amount)
            .FirstOrDefaultAsync();

        result.Should().NotBeNull();
        result!.Amount.Should().Be(100);
    }

    [SkippableFact]
    public async Task FirstOrDefaultAsync_WhenNoneMatch_ReturnsNull()
    {
        var col = await SeedAsync(new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .FirstOrDefaultAsync();

        result.Should().BeNull();
    }

    [SkippableFact]
    public async Task FirstAsync_WhenExists_ReturnsFirst()
    {
        var col = await SeedAsync(new OrderDocument { Status = "active", Amount = 99 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .FirstAsync();

        result.Amount.Should().Be(99);
    }

    [SkippableFact]
    public async Task FirstAsync_WhenNoneMatch_ThrowsInvalidOperationException()
    {
        var col = await SeedAsync(new OrderDocument { Status = "pending" });

        var act = async () => await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .FirstAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*no elements*");
    }

    [SkippableFact]
    public async Task SingleOrDefaultAsync_WhenOneMatch_ReturnsIt()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active", Amount = 42 },
            new OrderDocument { Status = "pending", Amount = 1 });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .SingleOrDefaultAsync();

        result.Should().NotBeNull();
        result!.Amount.Should().Be(42);
    }

    [SkippableFact]
    public async Task SingleOrDefaultAsync_WhenNoneMatch_ReturnsNull()
    {
        var col = await SeedAsync(new OrderDocument { Status = "pending" });

        var result = await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .SingleOrDefaultAsync();

        result.Should().BeNull();
    }

    [SkippableFact]
    public async Task SingleOrDefaultAsync_WhenMultipleMatch_ThrowsInvalidOperationException()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "active" },
            new OrderDocument { Status = "active" });

        var act = async () => await col.AsLinqQueryable()
            .Where(o => o.Status == "active")
            .SingleOrDefaultAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*more than one element*");
    }

    [SkippableFact]
    public async Task LongCountAsync_ReturnsLong()
    {
        var col = await SeedAsync(
            new OrderDocument { Status = "x" },
            new OrderDocument { Status = "x" });

        var count = await col.AsLinqQueryable().LongCountAsync();

        count.Should().Be(2L);
        count.Should().BeOfType(typeof(long));
    }

    [SkippableFact]
    public async Task ForEachAsync_StreamsAllDocuments()
    {
        var col = await SeedAsync(
            new OrderDocument { Amount = 1 },
            new OrderDocument { Amount = 2 },
            new OrderDocument { Amount = 3 });

        var amounts = new List<decimal>();
        await col.AsLinqQueryable().ForEachAsync(o =>
        {
            amounts.Add(o.Amount);
            return Task.CompletedTask;
        });

        amounts.Should().HaveCount(3);
    }
}
