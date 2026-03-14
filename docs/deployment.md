# LinqToMongoDB — Deployment Guide

Artifact type: **NuGet package**
Registries: NuGet.org (public) · GitHub Packages (private/public)

---

## Prerequisites

- [.NET SDK](https://dotnet.microsoft.com/download) ≥ 8.0 (for building; runtime targets are `netstandard2.1` and `net8.0`)
- `dotnet` CLI in `PATH`
- Git

## Build from Source

```bash
git clone <repo-url>
cd <repo-name>

# Restore dependencies
dotnet restore

# Build in Release mode
dotnet build --configuration Release

# Run all tests (unit + integration)
# Integration tests require a running MongoDB instance — set MONGO_URI env var
export MONGO_URI="mongodb://localhost:27017"
dotnet test --configuration Release

# Pack the NuGet package
dotnet pack src/LinqToMongoDB/LinqToMongoDB.csproj \
    --configuration Release \
    --no-build \
    --output ./artifacts
```

The `.nupkg` file will be in `./artifacts/` (e.g. `LinqToMongoDB.1.0.0.nupkg`).

## Install Locally (for development)

Add the `./artifacts` directory as a local NuGet source and reference the package:

```bash
# Register the local feed (one-time setup)
dotnet nuget add source ./artifacts --name LinqToMongoDBLocal

# In the consuming project
dotnet add package LinqToMongoDB --source LinqToMongoDBLocal
```

Or reference the project directly from a consuming project in the same repo:

```xml
<!-- In the consuming project's .csproj -->
<ItemGroup>
  <ProjectReference Include="../path/to/src/LinqToMongoDB/LinqToMongoDB.csproj" />
</ItemGroup>
```

## Import in a Consuming Project

After installing (local or registry):

```csharp
using LinqToMongoDB;

// Obtain IMongoCollection<T> from your app's MongoDB setup, then:
var results = await collection
    .AsLinqQueryable()
    .Where(x => x.Status == "active")
    .OrderByDescending(x => x.CreatedAt)
    .Take(50)
    .ToListAsync(cancellationToken);
```

See [docs/user-guide.md](user-guide.md) for full usage examples.

---

## Publish to NuGet.org

### Prerequisites

- A NuGet.org account with API key
- The API key must have **Push** permission for the `LinqToMongoDB` package ID

### Steps

```bash
# Pack (if not already done)
dotnet pack src/LinqToMongoDB/LinqToMongoDB.csproj \
    --configuration Release \
    --output ./artifacts

# Push to NuGet.org
dotnet nuget push ./artifacts/LinqToMongoDB.*.nupkg \
    --api-key $NUGET_API_KEY \
    --source https://api.nuget.org/v3/index.json
```

**Never hardcode the API key.** Inject it via the `NUGET_API_KEY` environment variable from your CI secret store.

### Versioning before publish

Update the `<Version>` property in `src/LinqToMongoDB/LinqToMongoDB.csproj` following [Semantic Versioning](https://semver.org/) before packing:

```xml
<Version>1.0.0</Version>
```

Tag the release commit **after** CI passes (never before):

```bash
git tag -a v1.0.0 -m "release: v1.0.0"
git push origin v1.0.0
```

### Verify

After push, the package appears on NuGet.org within a few minutes. Verify indexing:

```bash
dotnet add package LinqToMongoDB --version 1.0.0
```

---

## Publish to GitHub Packages

GitHub Packages hosts a NuGet feed scoped to your repository.

### Prerequisites

- A GitHub Personal Access Token (PAT) with `write:packages` scope
- The consuming project must have `read:packages` scope to install

### Configure the feed

```bash
dotnet nuget add source \
    https://nuget.pkg.github.com/<YOUR_GITHUB_ORG>/index.json \
    --name github \
    --username <YOUR_GITHUB_USERNAME> \
    --password $GITHUB_TOKEN \
    --store-password-in-clear-text
```

> `--store-password-in-clear-text` is required on Linux/macOS because the .NET credential provider does not use the OS keychain on those platforms. Always inject `GITHUB_TOKEN` from the environment — never commit it.

### Push

```bash
dotnet pack src/LinqToMongoDB/LinqToMongoDB.csproj \
    --configuration Release \
    --output ./artifacts

dotnet nuget push ./artifacts/LinqToMongoDB.*.nupkg \
    --api-key $GITHUB_TOKEN \
    --source github
```

### Consumers referencing GitHub Packages

Add the feed to the consuming project's `NuGet.config`:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="github" value="https://nuget.pkg.github.com/<YOUR_GITHUB_ORG>/index.json" />
  </packageSources>
  <packageSourceCredentials>
    <github>
      <add key="Username" value="<GITHUB_USERNAME>" />
      <add key="ClearTextPassword" value="%GITHUB_TOKEN%" />
    </github>
  </packageSourceCredentials>
</configuration>
```

Install:

```bash
dotnet add package LinqToMongoDB --version 1.0.0 --source github
```

---

## CI/CD Pipeline Integration

The CI pipeline (defined in `docs/cicd/linq-to-mongodb-pipeline.md`) handles build, test, pack, and publish automatically on a tagged commit.

Summary of the automated publish flow:

1. Developer creates `release/vX.Y.Z` branch, bumps `<Version>` in `.csproj`.
2. CI runs full pipeline: lint → build → unit tests → integration tests → security scan.
3. On green CI + manual approval gate: CI packs and pushes to both NuGet.org and GitHub Packages using secrets injected by the CI secret store.
4. Developer merges to `main` and tags `vX.Y.Z`.

See [docs/cicd/linq-to-mongodb-pipeline.md](cicd/linq-to-mongodb-pipeline.md) for full pipeline configuration.

---

## Rollback

NuGet packages are immutable once published — a pushed version cannot be modified.

To roll back consumers to a previous version:

```bash
# In the consuming project
dotnet add package LinqToMongoDB --version 0.9.0
```

To prevent new installs of a broken version on NuGet.org:

1. Log in to [nuget.org](https://www.nuget.org) → your package → **Manage** → **Unlist version**.
   Unlisting does not delete the package but hides it from search results; consumers pinned to that version can still restore it.

2. Publish a patch release (e.g. `1.0.1`) with the fix as quickly as possible.

For GitHub Packages, follow the same approach: unlist/delete the broken version via the GitHub UI under **Packages → LinqToMongoDB → Manage versions**, then publish a corrected version.
