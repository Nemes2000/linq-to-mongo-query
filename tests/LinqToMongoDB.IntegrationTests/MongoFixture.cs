using MongoDB.Driver;
using Xunit;

namespace LinqToMongoDB.IntegrationTests;

/// <summary>
/// xUnit collection fixture: connects to MongoDB via:
///   1. MONGO_URI environment variable (CI / pre-provisioned)
///   2. Testcontainers (requires Docker)
/// Each test gets its own isolated collection (random name) to avoid state bleed.
/// </summary>
public sealed class MongoFixture : IAsyncLifetime
{
    private IDisposable? _containerHandle;

    public IMongoClient Client { get; private set; } = null!;
    public IMongoDatabase Database { get; private set; } = null!;

    /// <summary>Set to a non-null message if MongoDB is unavailable; tests should skip.</summary>
    public string? SkipReason { get; private set; }

    public async Task InitializeAsync()
    {
        var mongoUri = Environment.GetEnvironmentVariable("MONGO_URI");

        if (!string.IsNullOrWhiteSpace(mongoUri))
        {
            Client = new MongoClient(mongoUri);
            Database = Client.GetDatabase("integration_tests");
            return;
        }

        // Try Testcontainers when Docker is available.
        try
        {
            var container = await StartContainerAsync();
            _containerHandle = container.Disposable;
            Client = new MongoClient(container.ConnectionString);
            Database = Client.GetDatabase("integration_tests");
        }
        catch (Exception ex) when (ex.Message.Contains("Docker") || ex is ArgumentException)
        {
            SkipReason = $"MongoDB unavailable (no MONGO_URI env var and Docker is not running): {ex.Message}";
        }
    }

    public async Task DisposeAsync()
    {
        if (_containerHandle is IAsyncDisposable ad)
            await ad.DisposeAsync();
        else
            _containerHandle?.Dispose();
    }

    /// <summary>Returns a fresh, isolated collection for a single test.</summary>
    public IMongoCollection<T> GetCollection<T>()
    {
        var name = $"{typeof(T).Name}_{Guid.NewGuid():N}";
        return Database.GetCollection<T>(name);
    }

    private static async Task<(string ConnectionString, IDisposable Disposable)> StartContainerAsync()
    {
        // Dynamically load Testcontainers so the fixture compiles without it being
        // a hard runtime dependency when Docker is absent.
        var containerType = Type.GetType(
            "Testcontainers.MongoDb.MongoDbBuilder, Testcontainers.MongoDb",
            throwOnError: true)!;

        dynamic builder = Activator.CreateInstance(containerType)!;
        dynamic container = builder.Build();
        await container.StartAsync();
        string cs = container.GetConnectionString();
        return (cs, (IDisposable)container);
    }
}

[CollectionDefinition("Mongo")]
public sealed class MongoCollection : ICollectionFixture<MongoFixture> { }
