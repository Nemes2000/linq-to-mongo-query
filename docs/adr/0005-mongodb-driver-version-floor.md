# 0005 — Set MongoDB.Driver 2.19.0 as the Minimum Version Floor; Test Against Both 2.x and 3.x

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` wraps `IMongoCollection<T>` to execute translated queries. Its Infrastructure layer calls `FindAsync`, `AggregateAsync`, `CountDocumentsAsync`, and related driver methods. The library must declare a NuGet dependency on `MongoDB.Driver` with a minimum version constraint.

MongoDB.Driver has two major active lines:

**Driver 2.x (latest stable: 2.28.x as of early 2026)**
- Targets `netstandard2.0` and `netstandard2.1`.
- `IAsyncCursor<T>`, `FindAsync`, `AggregateAsync`, `CountDocumentsAsync` stable since 2.10+.
- Legacy LINQ2 provider present (but not used by this library).
- Very widely deployed in production; most enterprise MongoDB .NET projects run 2.x.

**Driver 3.x (released 2024)**
- Targets `net6.0` and above only — drops `netstandard2.0`/`netstandard2.1`.
- Breaking API changes: `IMongoClient` interface revised, `IMongoCollection<T>.FindAsync` signature changes, new serializer infrastructure, removal of LINQ2 provider, revised `IAsyncCursor<T>` with `IAsyncEnumerable<T>` support.
- Not yet widely adopted in production as of early 2026; many teams are waiting for ecosystem library updates.

`LinqToMongoDB` receives an `IMongoCollection<T>` from the consumer — it does not create or own the MongoDB connection. Therefore, the driver version the library is compiled against must be compatible with the driver version the consumer's application uses. If the library compiles against Driver 3.x and the consumer application uses Driver 2.x, there will be a NuGet dependency conflict.

Simultaneously, locking only to Driver 2.x and never testing against Driver 3.x would leave consumers who have already migrated to Driver 3.x without a supported path.

## Decision

We will set `MongoDB.Driver` version `2.19.0` as the minimum NuGet dependency floor. The library's Infrastructure layer uses only the stable `IMongoCollection<T>` API surface common to both Driver 2.19+ and Driver 3.x (`FindAsync`, `AggregateAsync`, `CountDocumentsAsync`, `DistinctAsync`). No Driver 3.x-only types or method signatures appear in the library's code. The CI pipeline runs the full integration test suite against both the latest Driver 2.x patch release and the latest Driver 3.x patch release using separate test matrix rows.

Version 2.19.0 is chosen as the floor (not 2.10.0 or earlier) because 2.19.0 introduced `IMongoCollection<T>.AggregateAsync` overloads with `PipelineDefinition<TInput, TResult>` and stable `CancellationToken` propagation throughout the async cursor API — both required for correct async aggregation support.

## Alternatives Considered

### Require MongoDB.Driver 3.x as the minimum floor

Pin the NuGet dependency to `>= 3.0.0`, requiring consumers to be on Driver 3.x.

**Rejected because:** As of early 2026, the majority of production .NET MongoDB applications remain on Driver 2.x. Driver 3.x adoption is still early-stage and many ecosystem libraries (ODMs, identity providers, audit packages) have not yet published Driver 3.x-compatible releases. Requiring Driver 3.x would make `LinqToMongoDB` immediately unusable for the largest segment of the target audience. Driver 3.x-only APIs that `LinqToMongoDB` would gain access to (`IAsyncEnumerable<T>` cursor iteration) can be delivered as a `net8.0`-specific optimisation once Driver 3.x adoption grows, without making it a hard dependency today.

### Declare no MongoDB.Driver NuGet dependency (bring-your-own-driver)

Ship the library without a `MongoDB.Driver` package reference, expecting consumers to provide it via their own project. Use `<PackageReference ... PrivateAssets="all" />` or abstract the driver calls entirely behind an interface.

**Rejected because:** The Infrastructure layer builds `FilterDefinition<T>`, `SortDefinition<T>`, and `PipelineDefinition<T,TResult>` — types that come directly from `MongoDB.Driver`. Without the driver package, these types are undefined and the library cannot compile. A full driver abstraction (wrapping every driver type behind custom interfaces) would be a second major library — an `IMongoCollectionAdapter<T>` hierarchy of comparable scope to the translation library itself — with no end-user benefit, since all consumers of `LinqToMongoDB` are already using MongoDB.Driver.

### Publish two NuGet packages: LinqToMongoDB.Driver2 and LinqToMongoDB.Driver3

Maintain two separate packages, each compiled against a different driver major version.

**Rejected because:** This fragments the ecosystem, doubles the maintenance surface, and forces consumers to choose the correct package variant at install time — a common source of confusion and support burden. Since the Driver 2.x and Driver 3.x `IMongoCollection<T>` API surfaces overlap sufficiently for the v1 operator set (ADR 0003), a single package compiled against the 2.x floor and tested against both is the correct approach. If Driver 3.x-only APIs become necessary (e.g. native `IAsyncEnumerable<T>` cursor), a major version bump of `LinqToMongoDB` with a raised driver floor is the appropriate mechanism — not a parallel package.

## Consequences

**Positive:**
- `MongoDB.Driver >= 2.19.0` covers the overwhelming majority of production .NET MongoDB applications, maximising the addressable consumer base from day one.
- Single package, single NuGet dependency constraint — no consumer confusion about which variant to install.
- CI dual-matrix (Driver 2.x + Driver 3.x) provides confidence that the library works on both lines and will not regress when Driver 3.x adoption accelerates.
- The 2.19.0 floor is specific and justified — not an arbitrary round number — giving consumers a clear minimum to document in their own dependency audits.

**Negative / trade-offs:**
- The library cannot use Driver 3.x-only features (native `IAsyncEnumerable<T>` cursor, revised `BsonSerializer` APIs) in its core execution path. Any Driver 3.x optimisation must be gated behind a runtime version check or deferred to a future major release.
- CI dual-matrix adds build time: integration tests must run against two driver versions on every PR. Testcontainers must spin up a MongoDB instance for each matrix row.
- If Driver 2.x reaches end-of-life before `LinqToMongoDB` v2 is shipped, a patch release will be needed to raise the floor — this is a breaking change for any consumer still on an older 2.x patch.
- The NuGet dependency on `MongoDB.Driver` is a transitive dependency in every consumer application. If the consumer already pins `MongoDB.Driver` to a specific patch version, NuGet's version resolution must be verified to be non-conflicting — this is the consumer's responsibility but must be documented.

**Neutral:**
- `MongoDB.Driver` uses `[x, )` (minimum inclusive, no upper bound) NuGet version constraints by convention. `LinqToMongoDB` will follow the same convention: `<PackageReference Include="MongoDB.Driver" Version="2.19.0" />` (NuGet interprets this as `>= 2.19.0`).
- The CI matrix rows are: `{ driver: "2.x-latest", tfm: "netstandard2.1" }` and `{ driver: "3.x-latest", tfm: "net8.0" }`. This mirrors the TFM decision in ADR 0004.
- Driver version compatibility is tested at integration test level only (Testcontainers). Unit tests mock `IMongoCollection<T>` and are driver-version-agnostic.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
