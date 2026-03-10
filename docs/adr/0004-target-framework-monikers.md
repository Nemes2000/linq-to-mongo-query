# 0004 — Multi-Target netstandard2.1 and net8.0; Use Conditional Compilation for net8.0 Optimisations

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` is a reusable NuGet package. The chosen Target Framework Monikers (TFMs) determine which consumer runtimes can adopt the library and which C# / BCL features are available during implementation.

The realistic consumer landscape includes:
- **net8.0** and **net9.0** — current LTS and STS .NET releases; the majority of greenfield projects.
- **net6.0** — .NET 6 LTS, still in production at many enterprises (end of support November 2024, but widely deployed).
- **netstandard2.1** — required for Xamarin, Unity, and any host that targets the netstandard compatibility layer.
- **netstandard2.0** — older hosts and some edge runtimes. MongoDB.Driver 2.x supports `netstandard2.0`.

Constraints:
- MongoDB.Driver 2.x targets `netstandard2.0` and `netstandard2.1`. MongoDB.Driver 3.x targets `net6.0` and above only (see ADR 0005 for driver version floor decision).
- `System.Linq.Expressions` and `IQueryable<T>` (the core BCL surface this library depends on) are available on all of `netstandard2.0`, `netstandard2.1`, `net6.0`, and `net8.0`.
- `net8.0`-specific BCL improvements relevant to this library: `FrozenDictionary<K,V>` for operator-mapping lookup tables, `SearchValues<T>` for fast character scanning in field-name parsing, and `Span<T>`-based expression node pooling. These improve allocation and throughput but are not required for correctness.
- Multi-targeting doubles the CI build matrix and requires discipline to avoid accidentally using `net8.0`-only APIs in the `netstandard2.1` compilation unit.

The TFM choice is coupled to the driver version floor (ADR 0005): if the driver floor is MongoDB.Driver 3.x (`net6.0`+), then `netstandard2.1` multi-targeting is only useful for consumers who bring their own driver adapter — an unlikely scenario for a translation library.

## Decision

We will multi-target `netstandard2.1` and `net8.0`. The `netstandard2.1` target ensures the library works with MongoDB.Driver 2.x and any netstandard2.1-compatible host (including .NET 6 and .NET 7 via the compatibility shim). The `net8.0` target enables performance optimisations (`FrozenDictionary`, `Span`-based pooling) gated behind `#if NET8_0_OR_GREATER` preprocessor symbols. No `net8.0`-only types appear in the public API surface — the `netstandard2.1` build defines the public contract.

`net6.0` is not added as an explicit TFM because `netstandard2.1` covers it via the compatibility layer; an explicit `net6.0` target would add CI cost with no additional API surface.

## Alternatives Considered

### net8.0 only

Target exclusively `net8.0`, requiring consumers to be on .NET 8 or .NET 9.

**Rejected because:** This immediately excludes all consumers on .NET 6 (still widely deployed in enterprise as of 2026) and all `netstandard2.1`-compatible hosts. MongoDB.Driver 2.x — which many production systems still run — targets `netstandard2.0`/`netstandard2.1`; a `net8.0`-only library cannot be referenced alongside Driver 2.x without upgrading the entire application. Given that the library's entire value is LINQ translation (a BCL feature unchanged since .NET Standard 2.0), restricting to `net8.0` only narrows the audience without a commensurate technical benefit.

### netstandard2.0 only

Target `netstandard2.0` to maximise compatibility, including Unity and very old hosts.

**Rejected because:** `netstandard2.0` lacks `IAsyncEnumerable<T>`, `IAsyncDisposable`, and `ValueTask<T>` — all of which are required for correct async query materialisation (`await foreach`, async cursor iteration). Polyfilling these via `Microsoft.Bcl.AsyncInterfaces` adds a transitive dependency and introduces subtle behavioural differences across runtimes. `netstandard2.1` has native support for all three and is the minimum viable baseline for a correct async query library.

### net6.0 + net8.0 (no netstandard2.1)

Explicitly target `net6.0` and `net8.0`, skipping netstandard entirely.

**Rejected because:** Explicit `net6.0` targeting produces a TFM that NuGet resolves for .NET 6 and .NET 7 consumers, but `netstandard2.1` achieves the same coverage via the compatibility layer without an extra compilation unit. Adding `net6.0` as a distinct TFM only adds CI cost (third build matrix row, third test run) with no API surface difference over `netstandard2.1` for the operators this library uses. If `net6.0`-specific BCL APIs become necessary in future, a new ADR will be raised to add that TFM at that time.

## Consequences

**Positive:**
- `netstandard2.1` coverage includes .NET 6, .NET 7, Xamarin.iOS, Xamarin.Android, and Unity — maximum consumer reach without a `netstandard2.0` polyfill burden.
- `net8.0` target allows allocation-reducing optimisations (`FrozenDictionary` for operator tables, `Span`-based field name validation) that improve performance for high-query-frequency consumers without affecting the public API contract.
- The public API is defined entirely in the `netstandard2.1` build — no `net8.0`-only types leak into the public surface, ensuring the API is identical across both targets.
- Aligned with MongoDB.Driver 2.x (`netstandard2.0`/`netstandard2.1`) — consumers on Driver 2.x can adopt the library without a driver upgrade (subject to ADR 0005 resolution).

**Negative / trade-offs:**
- Two-TFM CI matrix: every PR runs build, lint, unit tests, and integration tests twice. This increases CI duration and cost.
- `#if NET8_0_OR_GREATER` guards in implementation files reduce readability and are easy to misconfigure — a `net8.0`-only type accidentally used in the `netstandard2.1` branch will compile on `net8.0` but fail on `netstandard2.1` builds. Requires strict CI enforcement that the `netstandard2.1` build is always run and never skipped.
- Contributors must be aware of the two-TFM constraint and check both compilation units when adding new internal utilities.
- If MongoDB.Driver 3.x is chosen as the floor (ADR 0005), the `netstandard2.1` target covers an overlap that may not be needed — the TFM strategy should be revisited after ADR 0005 is accepted.

**Neutral:**
- The `.csproj` `<TargetFrameworks>` element will be `netstandard2.1;net8.0` (note plural). NuGet resolves the most specific TFM at consumer build time.
- Test projects target `net8.0` only — there is no need to run tests twice on two TFMs since the `netstandard2.1` and `net8.0` compilation units share all logic except the `#if`-gated optimisation paths, which have their own dedicated benchmark tests.
- The NuGet package README must state the supported runtimes explicitly.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
