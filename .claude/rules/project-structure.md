---
paths:
  - "src/**/*.py"
  - "src/**/*.cs"
  - "main.py"
  - "pyproject.toml"
  - "**/*.csproj"
  - "**/*.sln"
---
# Project Structure

## Python (FastAPI + Clean Architecture)

```
<service-name>/
├── src/
│   └── <service_name>/
│       ├── domain/              # Pure Python — no framework deps
│       │   ├── models/          # Entities, value objects, aggregates
│       │   ├── events/
│       │   └── exceptions/
│       ├── application/         # Orchestration — no I/O
│       │   ├── commands/
│       │   ├── queries/
│       │   └── services/
│       ├── infrastructure/      # All external dependencies
│       │   ├── db/
│       │   │   ├── models/      # SQLAlchemy ORM models
│       │   │   ├── repositories/
│       │   │   └── migrations/  # Alembic
│       │   ├── cache/
│       │   ├── messaging/
│       │   └── http/
│       ├── api/                 # FastAPI presentation layer
│       │   ├── v1/
│       │   │   ├── routers/     # One file per resource
│       │   │   └── schemas/     # Pydantic request/response models
│       │   └── middleware/
│       └── core/                # Config, DI wiring, logging setup
├── tests/unit/ integration/ e2e/
├── main.py                      # Composition root
├── pyproject.toml
├── Dockerfile
└── .editorconfig
```

Layer imports: domain/ → stdlib only · application/ → domain/ only · infrastructure/ → domain/ + application/ · api/ → application/ + core/ · core/ → nothing from service layers · main.py is the only composition root.

Naming: dirs snake_case · one module per domain concept · routers named after resource (users.py) · schemas suffixed _request/_response · ORM models distinct from domain models.

---

## .NET (Clean Architecture)

```
<ServiceName>/
├── src/
│   ├── <ServiceName>.Domain/         # No framework deps, zero NuGet
│   │   ├── Entities/ ValueObjects/ Events/ Exceptions/
│   ├── <ServiceName>.Application/    # Domain only — no EF/HTTP/bus
│   │   ├── Commands/ Queries/ Services/ Validators/
│   ├── <ServiceName>.Infrastructure/ # Owns DbContext + migrations
│   │   ├── Persistence/ Repositories/ Migrations/ Messaging/ Http/
│   └── <ServiceName>.Api/            # Composition root
│       ├── Controllers/ Middleware/ Filters/ Models/
│       ├── Program.cs
│       └── appsettings.json
├── tests/
│   ├── <ServiceName>.UnitTests/
│   ├── <ServiceName>.IntegrationTests/
│   └── <ServiceName>.E2eTests/
├── <ServiceName>.sln
├── Dockerfile
└── .editorconfig
```

Layer refs: Domain ← Application ← Infrastructure ← Api. DI registration only in Program.cs. One controller per resource — no business logic in controllers. Validators in Application/Validators/ only.

Naming: projects PascalCase.LayerName · controllers {Resource}Controller.cs · commands/queries verb-noun (CreateOrderCommand) · DTOs {Resource}Request.cs/{Resource}Response.cs.
