---
name: spec-service
description: Generates a microservice specification document in docs/architecture/ and writes it to disk. Triggers when defining or redesigning a single microservice — "spec the order service", "design service X", "define the payment service", "what should the user service look like", "create a spec for Y service". Produces a full markdown spec covering bounded context, hexagonal layers, dependencies, resilience, data ownership, observability plan, security requirements, and links to downstream specs.
---

# Microservice Specification Generator

## Execution Steps

1. **Extract service details from the conversation.** Look for:
   - Service name and primary domain responsibility
   - Tech stack (language, framework, database)
   - Team/owner
   - Known external dependencies (other services, external APIs, message broker)
   - Known domain entities and key use cases

2. **Ask for missing information before writing.** If service name or core responsibility cannot be inferred, ask:
   - What is the service name and what business problem does it solve?
   - What is the primary tech stack?
   - What are the key domain entities it owns?
   - What other services or systems does it depend on?

3. **Write the file** to `docs/architecture/service-<service-name>.md`. Substitute all real values — do not leave any placeholder text in the output.

4. **After writing**, confirm the file path and list which downstream specs still need to be created:
   - Run `/diagrams` to generate class, sequence, and state diagrams before implementation
   - Run `/spec-api` if the service exposes a REST API
   - Run `/spec-event` for each event it publishes or consumes
   - Run `/spec-resilience` to define caching, retry, circuit breakers, and timeout budgets
   - Run `/spec-cicd` to define the CI pipeline stages and quality gates
   - Run `/spec-deployment` to define deployment strategy, promotion gates, and rollback
   - Run `/spec-adr` for each decision flagged in section 7

---

## Rules to Apply While Writing

- Each service owns exactly one bounded context. If responsibilities span multiple contexts, flag this as a design issue.
- Dependency direction in code: Interfaces → Application → Domain. Never the reverse.
- All sync calls must define timeout, retry (exponential backoff + jitter), and circuit breaker.
- Each service owns its own data store exclusively — no cross-service DB access.
- UUID v4 surrogate keys. `created_at`/`updated_at` on every table (UTC, DB-managed). Soft deletes for audit entities.
- PII fields must be identified and tagged before any table is created.
- Health endpoints: `/health/live` (no deps, always 200, < 100ms), `/health/ready` (checks all dependencies, returns 503 if any unhealthy), `/health/startup` (slow-start probe only). All unauthenticated.
- Metrics: Prometheus format at `GET /metrics`. RED per endpoint + USE per resource. Histograms for latency, never summaries. No high-cardinality labels.
- Tracing: OpenTelemetry SDK only. W3C Trace Context propagation. Export via OTel Collector — never directly to vendor.
- Logging: structured JSON to stdout. Required fields: `timestamp`, `level`, `service`, `correlation_id`, `trace_id`, `span_id`, `message`. No PII in any log field.
- SLOs: availability %, p99 latency budget, and error rate ceiling must be defined. Burn-rate alerting (two-window: fast + slow). Every alert has a `runbook_url`.
- Dashboard stored as code in `docs/dashboards/`. On-call rotation defined before production launch.
- Auth: OAuth2 + OIDC for user-facing. JWT for east-west. RBAC/ABAC enforced at service level.

---

## Output Format

Write a file at `docs/architecture/service-<service-name>.md` with this content, all values filled from context:

# Service Specification — [ServiceName]

**Status:** Draft
**Date:** [today's date]
**Owner:** [team name or "TBD"]
**Repo:** [repo URL or "TBD"]
**Stack:** [language] / [framework] / [database]

---

## 1. Identity & Bounded Context

**Purpose:** [One sentence — what business problem this service solves.]

**Bounded context:** [The single domain concept this service owns. No other service owns this concept.]

**Responsibilities:**
- [What it does — be specific]

**Out of scope:**
- [What it explicitly does NOT do — prevents scope creep. If unclear, note it as TBD.]

---

## 2. Hexagonal Layer Breakdown

### Domain (innermost — no framework, ORM, or I/O dependencies)

**Key entities:** [List domain model names]

**Key domain rules / invariants:** [Business rules enforced in the domain layer]

### Application (orchestrates domain, depends on interfaces it defines)

**Key use cases:**
- [UseCase1: one-line description]
- [UseCase2: one-line description]

### Infrastructure (outer — implements Application interfaces)

**Adapters:**
- [DB adapter: e.g. PostgreSQL via SQLAlchemy / EF Core]
- [HTTP client: e.g. calls to PaymentService via httpx]
- [Broker: e.g. Kafka producer for OrderPlaced events]

### Interfaces (outer — controllers, consumers, jobs)

**Entry points:**
- [e.g. REST controllers for orders API]
- [e.g. Kafka consumer for UserCreated events]

> Dependency rule: Interfaces → Application → Domain. Never reverse. No circular deps.

---

## 3. External Dependencies & Resilience

### Synchronous dependencies

| Dependency | Type | Timeout | Retry | Circuit breaker | Criticality |
|---|---|---|---|---|---|
| [service/DB/API] | [sync HTTP / DB / cache] | [ms] | [max N, exponential backoff + jitter] | [open after N failures, half-open after Xs] | [Critical / Non-critical] |

All sync calls: timeout set at call site + retry with exponential backoff + jitter + circuit breaker.
Service remains partially functional when non-critical dependencies are unavailable.

### Consumed events

| Event | Producer | Partition key | Idempotency field | DLQ |
|---|---|---|---|---|
| [EventName] | [service] | [field or "none"] | [eventId or other field] | [topic].dlq |

### Published events

| Event | Consumers | Spec |
|---|---|---|
| [EventName] | [services] | [docs/events/event-name-spec.md] |

---

## 4. Data Ownership

**Data store:** [technology and version, e.g. PostgreSQL 16]

**Schema ownership:** This service owns its schema exclusively. No other service accesses this database directly.

### Key entities

| Table / Collection | PII fields | Encrypted at rest | Soft delete | Retention |
|---|---|---|---|---|
| [table name] | [field names or "none"] | [Yes / No] | [Yes / No] | [period or "N/A"] |

**Migration tool:** [Alembic (Python) / EF Core Migrations (.NET)]

**Data modelling applied:**
- UUID v4 primary keys. No integer IDs exposed externally.
- `created_at`, `updated_at` on every table (UTC, managed by DB default/trigger).
- Soft deletes (`deleted_at`) on entities requiring audit or compliance.
- Enum values stored as strings.

### GDPR / compliance
- Retention periods: [define per data class, or "TBD"]
- Right-to-erasure cascade: [list all stores — DB, cache, search index — or "N/A"]
- Right-to-portability: [endpoint or "N/A"]

---

## 5. Observability

### Health Endpoints

All endpoints are unauthenticated. Never guard with auth middleware.

| Endpoint | Purpose | Checks dependencies? | Max response time | Healthy status code |
|---|---|---|---|---|
| `GET /health/live` | Process alive | No | < 100ms | 200 |
| `GET /health/ready` | Ready to serve traffic | Yes — [list each: DB, cache, broker] | < 500ms | 200 (503 if any dependency unhealthy) |
| `GET /health/startup` | Slow-start init complete | Yes — same as ready | n/a | 200 (used by startup probe only) |

Response schema (all endpoints):
```json
{
  "status": "healthy|degraded|unhealthy",
  "dependencies": {
    "<dependency-name>": "healthy|unhealthy"
  }
}
```

### Metrics

**Stack:** Prometheus format exposed at `GET /metrics`.
- Python: `opentelemetry-sdk` + `prometheus-client`
- .NET: `OpenTelemetry.Instrumentation.*` + `prometheus-net`

**Naming convention:** `<namespace>_<subsystem>_<name>_<unit>` (e.g. `http_server_request_duration_seconds`)

**Standard labels on all metrics:** `service`, `endpoint`, `http_method`, `status_code`, `environment`
No high-cardinality labels (no user IDs, request IDs, or trace IDs in label values).

**RED metrics (per endpoint):**

| Metric | Type | Description |
|---|---|---|
| `http_server_requests_total` | Counter | Request count by `endpoint`, `http_method`, `status_code` |
| `http_server_request_duration_seconds` | Histogram | Latency — p50, p95, p99 per endpoint |
| `http_server_errors_total` | Counter | 5xx responses by `endpoint` |

**USE metrics (per infrastructure resource):**

| Metric | Type | Resource |
|---|---|---|
| [e.g. `db_connection_pool_utilization`] | Gauge | DB connection pool |
| [e.g. `cache_memory_utilization_bytes`] | Gauge | Cache |
| [e.g. `queue_depth_total`] | Gauge | Message broker |

**Business metrics:**

| Metric | Type | Description |
|---|---|---|
| [e.g. `orders_placed_total`] | Counter | [Domain event count — not mixed into RED metrics] |

Use histograms for latency — never summaries.

### Distributed Tracing

**Stack:** OpenTelemetry SDK only. Export via OpenTelemetry Collector — never directly to a vendor backend.
- Python: `opentelemetry-sdk`
- .NET: `OpenTelemetry.Extensions.Hosting`

**Propagation:** W3C Trace Context — `traceparent` + `tracestate` on all outbound calls.

**Span requirements:**
- Every inbound request = root span
- All outbound I/O (HTTP, DB, cache, broker) = child spans
- Async jobs/consumers: propagate `traceparent` in job payload or message headers

**Required span attributes:** `service.name`, `http.method`, `http.url`, `http.status_code`, `db.system`, `db.statement` (sanitized — no PII, no bind values)

**Sampling:**
- Dev / staging: 100%
- Production: [adaptive / tail-based — specify rate]
- Never 0%

### Structured Logging

**Stack:**
- Python: `structlog` or `python-json-logger`
- .NET: `Serilog` with JSON sink

**Output:** stdout as structured JSON event stream. Log aggregation is external — never managed by the app.

**Required fields on every log entry:**

| Field | Type | Example |
|---|---|---|
| `timestamp` | ISO 8601 UTC | `2026-03-08T12:00:00.000Z` |
| `level` | string | `INFO` |
| `service` | string | `[service-name]` |
| `correlation_id` | string | request-scoped ID |
| `trace_id` | string | OTel trace ID |
| `span_id` | string | OTel span ID |
| `message` | string | human-readable event description |
| [e.g. `order_id`] | string | [service-specific context field] |

**Level guide:** `DEBUG` (dev only) · `INFO` · `WARN` (unexpected but recoverable) · `ERROR` (requires attention) · `FATAL`

**Rules:**
- ERROR and FATAL are never sampled. DEBUG/INFO may be sampled on high-throughput paths.
- No PII, tokens, or credentials in any log field — including error messages and stack traces.
- Errors include: error type + sanitized message + stack trace. Never swallow exceptions silently.

### SLOs

| SLO | Target | Measurement window |
|---|---|---|
| Availability | [e.g. 99.9%] | 30-day rolling |
| p99 latency | [e.g. < 500ms] | 30-day rolling |
| Error rate ceiling | [e.g. < 0.1%] | 30-day rolling |

**Error budget:** `1 - availability_target` over 30 days. Burn rate alerts fire before budget is exhausted.

### Alerting

**Stack:** Prometheus Alertmanager for routing. Grafana for SLO dashboards.
**Principle:** Google SRE error budget burn rate — alerts fire on burn rate, not raw metric thresholds.
Every alert must have a `runbook_url` annotation pointing to `docs/runbooks/<alert-name>.md`.

| Alert | Condition | Severity | Runbook |
|---|---|---|---|
| High error rate — fast burn | Error budget burn rate > 14× over 1h | P1 (page anytime) | docs/runbooks/[service-name]-high-error-rate.md |
| High error rate — slow burn | Error budget burn rate > 3× over 6h | P2 (page business hours) | docs/runbooks/[service-name]-high-error-rate.md |
| p99 latency — fast burn | Latency budget burn rate > 14× over 1h | P1 | docs/runbooks/[service-name]-latency.md |
| p99 latency — slow burn | Latency budget burn rate > 3× over 6h | P2 | docs/runbooks/[service-name]-latency.md |
| Readiness probe failing | `GET /health/ready` returning non-200 | P1 | docs/runbooks/[service-name]-health-degraded.md |
| [Service-specific alert] | [condition] | [P1/P2/P3] | [runbook path] |

Severity: `P1` (page anytime) · `P2` (page business hours) · `P3` (ticket only)
Noisy, stale, or never-firing alerts are bugs — reviewed and culled quarterly.

### Dashboards & On-Call

**Standard service dashboard** (stored as code in `docs/dashboards/[service-name].json`):
- RED metrics per endpoint (rate, error rate, p50/p95/p99 latency)
- Health status panel (live, ready)
- Error rate vs SLO budget remaining
- Saturation (connection pool, queue depth)
- Dependency map — all upstream and downstream services

**On-call:** rotation defined and tested before production launch. No service goes live without it.
**Post-mortem:** blameless post-mortem required for every P1/P2 incident. Template: `docs/runbooks/postmortem-template.md`.

---

## 6. Security Requirements

**Authentication:**
- User-facing: OAuth2 + OIDC. JWT validated (`exp`, `iss`, `aud`) on every request.
- East-west: JWT service tokens. mTLS via service mesh.

**Authorization model:** [RBAC / ABAC]

| Role | Permissions |
|---|---|
| [role] | [what operations are allowed] |

Least privilege. Default deny. Authorization enforced at service level, not only gateway. Ownership checks on every resource (user A cannot access user B's data).

**Secrets:** Injected via secrets manager at runtime. Never in code, config files, or container images.

**Threat model:** Required at `docs/threat-model.md` before production launch.

---

## 7. ADR Checklist

These decisions require a `/spec-adr` before implementation:

- [ ] Why a new service for this bounded context? (always required for new services)
- [ ] Data store technology choice: [technology]
- [ ] Messaging technology choice: [if applicable]
- [ ] Significant external dependencies: [list]
- [ ] Any departure from standard Clean/Hexagonal pattern: [describe if applicable]

---

## 8. Links

- API spec: [docs/api/[service-name]-api.md] — run `/spec-api` to generate
- Event contracts: [docs/events/[event-name]-spec.md] — run `/spec-event` per event
- ADRs: docs/adr/
- Threat model: docs/threat-model.md
- Runbook: docs/runbooks/[service-name].md
