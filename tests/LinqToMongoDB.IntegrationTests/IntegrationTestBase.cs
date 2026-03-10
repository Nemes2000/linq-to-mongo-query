using Xunit;

namespace LinqToMongoDB.IntegrationTests;

/// <summary>
/// Base class that skips tests when MongoDB is unavailable (no Docker, no MONGO_URI).
/// </summary>
public abstract class IntegrationTestBase
{
    protected IntegrationTestBase(MongoFixture mongo)
    {
        Skip.If(mongo.SkipReason is not null, mongo.SkipReason ?? string.Empty);
    }
}
