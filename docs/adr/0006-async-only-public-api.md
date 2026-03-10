# 0006 — Expose an Async-Only Execution API; Keep Translation Synchronous

**Status:** Proposed

**Date:** 2026-03-08

## Context

`LinqToMongoDB` has two distinct phases of work for every query:

1. **Translation** — walking the LINQ expression tree, building the IR, running the `QueryPlanner`, and producing MongoDB driver definitions (`FilterDefinition<T>`, `PipelineDefinition<T,TResult>`, etc.). This is pure in-memory CPU work with no I/O; it is inherently synchronous and takes microseconds.

2. **Execution** — dispatching the translated query to `IMongoCollection<T>` via `FindAsync`, `AggregateAsync`, `CountDocumentsAsync`, etc., and materialising the result cursor. This is I/O-bound network work; the MongoDB.Driver only exposes async methods for these operations in its modern API.

The question is whether the library's public terminal methods (`ToListAsync`, `FirstOrDefaultAsync`, `CountAsync`, etc.) should also expose synchronous overloads (`ToList`, `FirstOrDefault`, `Count`).

Providing synchronous overloads over an inherently async driver requires one of:
- Calling `.GetAwaiter().GetResult()` or `.Result` on the `Task` returned by the driver — which blocks the calling thread and is known to deadlock in ASP.NET Core, Blazor Server, and any host with a single-threaded synchronisation context.
- Running the async operation on a thread pool thread via `Task.Run(...).GetAwaiter().GetResult()` — which adds a thread switch, wastes thread pool capacity, and is an anti-pattern explicitly prohibited by the project coding rules (`no blocking I/O inside async`).

The .NET ecosystem standard (established by EF Core, Dapper, and the MongoDB.Driver itself) is async-only for I/O terminal operations. Providing sync wrappers would make `LinqToMongoDB` an outlier that actively encourages unsafe patterns.

Constraints:
- Project coding rules: "No blocking I/O inside async (`time.sleep`, sync DB/HTTP). .NET: propagate `CancellationToken` everywhere."
- The library targets ASP.NET Core as the primary host environment, where synchronous I/O on a request thread degrades throughput under load.
- Unit tests using `xUnit` can `await` async methods directly; there is no testing friction from async-only terminals.

## Decision

We will expose an async-only execution API for all terminal operations that result in I/O. `ToListAsync`, `FirstOrDefaultAsync`, `SingleOrDefaultAsync`, `CountAsync`, `AnyAsync`, and `ForEachAsync` are the only materialisation methods provided. All accept a `CancellationToken` parameter. The expression tree translation phase remains synchronous (it performs no I/O). No synchronous wrappers (`ToList`, `FirstOrDefault`, etc.) are provided by the library.

## Alternatives Considered

### Expose both sync and async overloads (sync wraps async via Task.Run)

Add `ToList()`, `FirstOrDefault()`, `Count()` etc. as synchronous overloads that internally call `Task.Run(() => ...Async()).GetAwaiter().GetResult()`.

**Rejected because:** `Task.Run` to unblock a sync call is an explicit anti-pattern in the .NET threading model. It consumes a thread pool thread for the duration of the I/O operation, reducing server throughput under load. It provides no safety guarantee against deadlock in all host configurations — for example, in unit test runners with custom synchronisation contexts. This approach would cause the library to violate the project's own coding rules and set a bad example in a widely-used NuGet package. Any developer who calls `ToList()` in an ASP.NET Core controller will silently degrade their application's performance without any warning.

### Expose sync overloads using .GetAwaiter().GetResult() directly

Add synchronous terminals that block via `.GetAwaiter().GetResult()` — the simplest possible sync wrapper.

**Rejected because:** `.GetAwaiter().GetResult()` on a `Task` deadlocks in ASP.NET Classic (Web Forms, MVC 5), Blazor Server, and any context with a `SynchronizationContext` that does not support re-entrancy. This is a well-documented .NET pitfall. Shipping a library that exposes this pattern as a first-class API would generate support incidents and reputation damage for a library whose core value proposition is correctness and type safety. EF Core deliberately removed its synchronous `ToList()`/`First()` etc. overloads from EF Core 1.0 for the same reason.

### Expose sync overloads only for the translation phase, not execution

Add sync methods that return a translated `FilterDefinition<T>` or `PipelineDefinition<T,TResult>` without executing — no sync execution overloads.

**Not rejected — this is already included in the decision.** The `MongoTranslator` static class (ADR 0002) exposes synchronous translation methods that return driver definitions without executing them. This is distinct from sync execution terminals and is fully safe. The rejected alternatives above concern sync wrappers around the I/O execution step, not the translation step.

## Consequences

**Positive:**
- Eliminates an entire class of deadlock bugs that sync-over-async introduces in ASP.NET Core, Blazor Server, and hosted service contexts.
- Consistent with the .NET ecosystem standard: EF Core, Dapper, and MongoDB.Driver itself all use async-only terminal APIs.
- Every execution terminal accepts `CancellationToken`, enabling proper request cancellation propagation — impossible with sync wrappers.
- Aligns with project coding rules without exception or documented suppression.
- `IAsyncEnumerable<T>` via `await foreach` is the idiomatic cursor iteration pattern on `netstandard2.1`+; the async-only API supports this naturally.

**Negative / trade-offs:**
- Consumers migrating from synchronous codebases (older .NET Framework apps, console tools) must adopt `async`/`await` to use the library — this is a migration cost, not a library limitation, but it is a friction point for some adopters.
- Unit tests that call terminal methods must be `async Task` test methods. This is standard practice in xUnit and NUnit but may surprise developers unfamiliar with async test patterns.
- There is no `ToList()` escape hatch for cases where a consumer genuinely cannot use async (e.g. a class constructor). Consumers in this situation must use `MongoTranslator` to obtain a `FilterDefinition<T>` and execute it manually via the driver's own synchronous (if available) or async API.

**Neutral:**
- The translation phase (`Expression` tree → IR → driver definitions) is synchronous and has no async surface. Only the execution dispatch is async. This split is exposed clearly in the library architecture and documentation.
- `CancellationToken` is a non-optional parameter on all async terminals — callers must explicitly pass `CancellationToken.None` if they have no token. This is a deliberate ergonomic choice to make cancellation handling visible rather than opt-in.
- The library follows the `*Async` naming suffix convention for all I/O methods, consistent with the .NET framework naming guidelines.

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*
