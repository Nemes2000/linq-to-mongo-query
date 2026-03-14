# LinqToMongoDB

> Translate .NET LINQ expression trees into optimal MongoDB driver calls at runtime.

![Build](https://img.shields.io/github/actions/workflow/status/your-org/linq-to-mongodb/ci.yml)
![Coverage](https://img.shields.io/codecov/c/github/your-org/linq-to-mongodb)
![Version](https://img.shields.io/github/v/tag/your-org/linq-to-mongodb)
![NuGet](https://img.shields.io/nuget/v/LinqToMongoDB)

## Quick Start

```bash
dotnet add package LinqToMongoDB
```

```csharp
using LinqToMongoDB;

List<Order> results = await orders
    .AsLinqQueryable()
    .Where(o => o.Status == "pending" && o.Total > 100m)
    .OrderByDescending(o => o.CreatedAt)
    .Take(20)
    .ToListAsync(cancellationToken);
```

No `FilterDefinition<T>`, no `BsonDocument`, no hand-authored pipelines. Write LINQ — LinqToMongoDB selects the optimal `Find`, `Aggregate`, or scalar driver call at runtime.

**Targets:** `netstandard2.1` · `net8.0` · **MongoDB.Driver** ≥ 2.19.0

## Documentation

| Document | Description |
|---|---|
| [User Guide](docs/user-guide.md) | Installation, usage examples, configuration, supported operators, troubleshooting |
| [Deployment Guide](docs/deployment.md) | Build from source, publish to NuGet.org, GitHub Packages, rollback |
| [API Reference](docs/api/linq-to-mongodb-api.md) | Full public C# API contract and SemVer compatibility policy |
| [Architecture](docs/architecture/) | Service spec, system design, resilience spec |
| [ADRs](docs/adr/) | Architecture Decision Records (IR design, LINQ provider strategy, operator scope, TFMs, driver version floor, async-only API) |
| [CI/CD](docs/cicd/) | Pipeline and deployment specifications |

## Development

```bash
# Restore and build
dotnet restore && dotnet build --configuration Release

# Run unit tests
dotnet test tests/LinqToMongoDB.UnitTests

# Run integration tests (requires MongoDB)
export MONGO_URI="mongodb://localhost:27017"
dotnet test tests/LinqToMongoDB.IntegrationTests

# Format
dotnet format
```

All CI gates (lint, unit tests, integration tests, security scan) must be green before merging. See [docs/cicd/linq-to-mongodb-pipeline.md](docs/cicd/linq-to-mongodb-pipeline.md).

## License

MIT — see [LICENSE](LICENSE)
