---
paths:
  - "src/**/domain/**/*.py"
  - "src/**/infrastructure/db/**/*.py"
  - "src/**/infrastructure/cache/**/*.py"
  - "src/**/*.Domain/**/*.cs"
  - "src/**/*.Infrastructure/Persistence/**/*.cs"
  - "src/**/*.Infrastructure/Repositories/**/*.cs"
  - "src/**/*.Infrastructure/Migrations/**/*.cs"
  - "src/**/*DbContext.cs"
  - "src/**/*.Api/appsettings*.json"
---
# Data Rules

## Schema Ownership
- Each service owns exactly one schema/DB. No shared tables — ever. Cross-service access via API or events only.
- Python ORM: SQLAlchemy. .NET ORM: EF Core. Raw SQL only for performance-critical reads — never for writes.

## Migrations
- Tool: Python → Alembic; .NET → EF Core Migrations. Every schema change needs a versioned migration — no manual DDL.
- Migrations idempotent and forward-only in production. Destructive changes (drop/rename/type change) follow expand-contract: Expand (add) → Migrate (backfill + deploy) → Contract (remove old). Test in staging first. Never modify an already-applied migration.

## Data Modeling
- Prefer normalized. Denormalize only with proven need and documented justification.
- UUID v4 surrogate primary keys. Never expose auto-increment IDs externally. Soft deletes (`deleted_at`) for audit/compliance entities.
- Every table: `created_at`, `updated_at` (UTC, set by DB not app). Enums stored as strings. Nullable columns documented with explicit reason.

## PII & Sensitive Data
- Identify and tag PII fields in schema docs before creating any table. Encrypt at rest at column level. Access audit-logged separately.
- PII never in logs, errors, URLs, query params, or event payloads. Encryption keys via secrets manager — never in code.
- Data minimization: collect only what is strictly required.

## Data Retention & Deletion (GDPR)
- Retention policy (operational/audit/legal hold) defined per data class before production. Automated deletion/anonymization job for expired data.
- Right-to-erasure: cascade deletion to all stores (DB, cache, search, backups). Right-to-portability: export endpoint (JSON/CSV).
- Soft-delete first → hard-delete after retention period. Audit log of deletion retained separately.

## Event Schema
- Register in schema registry. Producers and consumers validate against it. No PII in event payloads (unless bus is E2E encrypted with restricted access). Use domain IDs (UUID), not DB PKs.
- Events are immutable after publish. Versioning follows the same breaking/non-breaking rules as API versioning — additive changes are safe, structural changes require a new event type.

## Transaction Handling
- Wrap all operations that must be atomic in a single DB transaction. Never rely on application-level compensation for DB failures.
- Never spread a business transaction across multiple HTTP calls — use the saga/outbox pattern for cross-service atomicity.
- Long-running transactions that hold locks are forbidden; break into smaller units.
- Outbox pattern for reliable event publishing: write the event to an outbox table in the same transaction as the state change, publish asynchronously.

## DB Indexing
- Index every foreign key and every field used in WHERE/ORDER BY on high-traffic queries.
- Composite index column order follows query selectivity — most selective column first.
- Never add indexes speculatively; measure query plans (EXPLAIN/EXPLAIN ANALYZE) first.
- Unused indexes impose write overhead — audit periodically and remove.

## Caching
- Cache is read-through only — DB is authoritative. Keys: `<service>:<entity>:<id>`. TTL required on every entry.
- Invalidate on write (update-then-invalidate). Never serve stale after confirmed write. No PII/tokens in shared caches without encryption.
