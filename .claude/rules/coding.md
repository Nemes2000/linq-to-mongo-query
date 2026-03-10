---
paths:
  - "src/**/*.py"
  - "tests/**/*.py"
  - "main.py"
  - "src/**/*.cs"
  - "tests/**/*.cs"
  - "**/pyproject.toml"
  - "**/setup.cfg"
  - "**/.flake8"
  - "**/.pylintrc"
  - "**/ruff.toml"
  - "**/.editorconfig"
  - "**/*.csproj"
  - "**/*.sln"
  - "**/.stylecop.json"
  - "**/Directory.Build.props"
---
# Coding Standards

## Tooling
- Python: ruff (lint+format), mypy. .NET: dotnet format, StyleCop/Roslyn. CI fails on any error — no suppressions without documented reason. .editorconfig at repo root.

## Naming
- Descriptive, domain-aligned. No abbreviations in public interfaces, API contracts, or event schemas.
- Python: `snake_case` functions/vars, `PascalCase` classes, `UPPER_SNAKE_CASE` constants. .NET: `PascalCase` types/methods/props, `camelCase` locals/params, `_camelCase` private fields.
- Booleans state a fact (`is_active`, `IsExpired`). No generic names: flag, data, temp, Manager, Helper, Utils, Handler without domain qualifier.

## Functions & Methods
- Single responsibility. ≤40 lines. Max 3 params — use parameter object/dataclass/record beyond that.
- No boolean params toggling behavior — split into two functions. Pure functions for business logic. Early returns over deep nesting.

## Error Handling
- Typed/named errors only. Never bare `Exception`. Never silently swallow — catch only what you can handle.
- Log with context (correlation ID) before re-raising. No exceptions for flow control — use typed results/discriminated unions.
- Python: custom hierarchy rooted in domain base. .NET: custom exception classes or `Result<T>`.

## Logging
- Structured JSON only. No string interpolation. Levels: DEBUG (dev) · INFO · WARN (recoverable) · ERROR (action required).
- Errors include: exception type, sanitized message, stack trace. Log fields defined in service spec (docs/architecture/service-*.md §5 Observability).

## Code Design
- Minimum complexity for current requirements. Abstractions only when serving ≥2 concrete current uses.
- DI over static calls/global state. Interfaces at layer boundaries, concrete types within. No circular deps. Direction: domain ← application ← infrastructure. Immutability preferred for domain objects.
- If `docs/diagrams/` contains diagrams for the current feature, they are the source of truth — read them before writing any domain or application code. See @.claude/rules/diagrams.md.

## Async & Concurrency
- No blocking I/O inside async (`time.sleep`, sync DB/HTTP). Python: use httpx, asyncpg, aiofiles. .NET: propagate `CancellationToken` everywhere.
- `asyncio.gather` for independent tasks; sequential `await` when ordering/atomicity matters. `CancelledError` must not be swallowed — re-raise after cleanup.
- Fire-and-forget tasks must have error handler or be awaited. No shared mutable state without sync primitives. Thread-pool tasks for CPU-bound work only.
- Every outbound network call (HTTP, DB, queue) must set an explicit timeout — no indefinite blocking. Default HTTP client timeout: 30s; override per-call for known slow operations. Propagate cancellation tokens so callers can abort in-flight work.

## Resource Management
- All closeable resources use `with` (Python) or `using` (C#). Released on both success and exception paths.
- Python: implement `__aenter__`/`__aexit__` for async resources. .NET: `IDisposable`/`IAsyncDisposable` for unmanaged/pooled resources.
- App-level clients (HTTP, DB pools) are singletons — never per-request.

## Module & Import Organisation
- Absolute imports only; relative only within same package's internals. `__init__.py` exports public surface only.
- No circular imports (= layer violation). One module per domain concept.

## Comments & Documentation
- Comments explain why, not what. Public APIs: docstrings/XML docs (purpose, params, return, exceptions).
- No TODO/FIXME without linked issue. Remove dead code — don't comment it out.

