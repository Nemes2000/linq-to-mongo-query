---
name: spec-system
description: Generates a system-level architecture specification document in docs/architecture/ and writes it to disk. Triggers when designing a new system, planning a major architectural initiative, or defining multiple services together — "design the system for X", "architect the order management platform", "new bounded context for Y", "how should the overall system look", "system design for Z". Produces a markdown doc covering service map, dependency graph, data flows, event topology, cross-cutting concerns, and a complete list of downstream specs to create.
---

# System Architecture Specification Generator

## Execution Steps

1. **Extract system details from the conversation.** Look for:
   - System or platform name
   - Business problem being solved
   - Services involved (names, responsibilities)
   - Data flows and integrations between services
   - External systems and dependencies
   - Events that flow between services

2. **Ask for missing information before writing.** If the system name or at least the core services cannot be inferred, ask:
   - What is the system or platform name?
   - What business problem does it solve?
   - What services are part of this system (even if not fully defined yet)?
   - What are the primary data flows (e.g. user places order → payment processed → notification sent)?

3. **Write the file** to `docs/architecture/system-<system-name>.md`. Substitute all real values — do not leave any placeholder text in the output. For anything genuinely unknown, write "TBD" not a placeholder token.

4. **After writing**, confirm the file path and list every downstream spec that needs to be created based on the services and events identified:
   - One `/spec-service` per service
   - One `/spec-api` per service with a REST API
   - One `/spec-event` per domain event in the topology
   - One `/spec-adr` per decision in the ADR triggers list

---

## Rules to Apply While Writing

- Each service owns exactly one bounded context. Flag any service that appears to span multiple contexts.
- No direct DB access across service boundaries. Cross-service data only via published API or events.
- Services are independently deployable. No simultaneous deploy dependencies.
- All east-west traffic through a service mesh or API gateway — never direct peer-to-peer.
- At-least-once event delivery. DLQ for every consumer.
- All sync calls require timeout + retry + circuit breaker — document the defaults.
- Threat model outline required (STRIDE) — full `docs/threat-model.md` required before production.

---

## Output Format

Write a file at `docs/architecture/system-<system-name>.md` with this content, all values filled from context:

# System Specification — [System Name]

**Status:** Draft
**Date:** [today's date]
**Owner:** [team]
**SLA targets:** Availability [X]% · p99 latency [X ms] · RPO [X] · RTO [X]

---

## 1. Purpose & Scope

**Problem statement:** [What business problem this system solves. One to three sentences.]

**Bounded contexts included:**
- [BoundedContext1] — [one-line responsibility]
- [BoundedContext2] — [one-line responsibility]

**Out of scope:**
- [What this system explicitly does not cover]

---

## 2. Service Map

| Service | Bounded context | Stack | Repo | Owner |
|---|---|---|---|---|
| [service-name] | [context] | [lang / framework / db] | [URL or TBD] | [team] |

**Architecture style:** Clean / Hexagonal within each service. Services communicate via API or events only — no direct DB access across boundaries.

**Service mesh / API gateway:** [technology, or TBD]

---

## 3. Dependency Graph

[Draw the dependency graph as ASCII or describe it clearly. Use arrows to show direction.]

```
[ServiceA] ──[sync REST]──► [ServiceB]
[ServiceA] ──[event: OrderPlaced]──► [ServiceC]
[ServiceC] ──[sync REST]──► [ExternalPaymentAPI]
```

### External dependencies

| System | Type | Criticality | Fallback behaviour |
|---|---|---|---|
| [name] | REST / gRPC / event / DB | Critical / Non-critical | [what happens when it's unavailable] |

---

## 4. Data Flow

[Describe each primary flow through the system as a numbered list. Be specific about which service owns what data.]

1. **[Flow name]** (e.g. Order placement)
   - [Actor] → [ServiceA] → [event: OrderPlaced] → [ServiceB] → [ServiceC]
   - [ServiceA] owns `orders` table. [ServiceB] maintains a read model derived from events.

2. **[Flow name]**
   - [describe the flow]

### Data ownership summary

| Entity | Owner service | Storage | PII |
|---|---|---|---|
| [entity] | [service] | [DB type] | Yes / No |

No service accesses another service's database directly. Cross-service data via published API or events only.

---

## 5. Event Topology

| Event | Producer | Consumers | Topic | Partition key | Ordering |
|---|---|---|---|---|---|
| [EventName] | [service] | [services] | [topic name] | [field or "none"] | [per partition by field / none] |

- At-least-once delivery. All consumers are idempotent.
- DLQ required for every consumer: `[topic].dlq`
- All event schemas must be registered in the schema registry before implementation.

---

## 6. Cross-Cutting Concerns

### Authentication & Authorisation
- User-facing: OAuth2 + OIDC. Tokens validated at API gateway and at each service.
- Service-to-service: JWT tokens + mTLS via service mesh. No unauthenticated east-west calls.
- Authorisation: RBAC/ABAC enforced at each service. Default deny. Ownership checks on every resource.

### Transport Security
- External: TLS 1.3, HSTS enforced.
- Internal east-west: mTLS via service mesh.

### Observability
- All services expose `GET /health/live`, `GET /health/ready`, `GET /metrics`.
- Distributed tracing: W3C Trace Context propagated across all calls. OpenTelemetry SDK. 100% sampling in dev/staging.
- Structured JSON logs to stdout: `timestamp`, `level`, `service`, `correlation_id`, `trace_id`, `span_id`.

### Resilience baseline (all sync calls)
- Timeout: set at call site.
- Retry: exponential backoff + jitter, max 3 attempts.
- Circuit breaker: open after 5 consecutive failures, half-open after 30s cooldown.
- Bulkhead: isolated connection pool per critical downstream.

### Secrets
- All secrets injected at runtime via secrets manager. Never in code, config files, or container images.

---

## 7. Threat Model Outline (STRIDE)

Full threat model required at `docs/threat-model.md` before any service goes to production.

| Threat | Surface | Mitigation |
|---|---|---|
| Spoofing | API endpoints | OAuth2/OIDC + JWT validation on every request |
| Tampering | Event payloads | Schema validation + immutable event log |
| Repudiation | User actions | Audit log with correlation IDs retained per policy |
| Information Disclosure | Logs / error responses | No PII in logs, sanitised error messages |
| Denial of Service | Public API endpoints | Rate limiting, payload size limits, circuit breakers |
| Elevation of Privilege | Auth flows | Least privilege, ownership checks, MFA for admin accounts |

[Add system-specific threats relevant to this domain.]

---

## 8. ADR Triggers

These decisions require a `/spec-adr` before implementation begins:

- [ ] Why these bounded contexts map to these services
- [ ] Data store technology choice per service: [list]
- [ ] Messaging broker / technology choice: [technology]
- [ ] API gateway / service mesh choice: [technology]
- [ ] Significant external dependencies: [list]
- [ ] Any departure from Clean/Hexagonal architecture pattern: [describe if applicable]

---

## 9. Downstream Specs Required

Create the following specs to complete this system design:

**Service specs** (one per service — `/spec-service`):
- [ ] docs/architecture/service-[name].md

**API specs** (one per service with REST API — `/spec-api`):
- [ ] docs/api/[service-name]-api.md

**Event contracts** (one per event — `/spec-event`):
- [ ] docs/events/[event-name]-spec.md

**ADRs** (one per decision above — `/spec-adr`):
- [ ] docs/adr/NNNN-[decision-title].md
