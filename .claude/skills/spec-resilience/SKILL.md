---
name: spec-resilience
description: Generates a cross-cutting resilience and caching specification document in docs/architecture/ and writes it to disk. Triggers when defining or reviewing caching strategies, retry policies, circuit breakers, bulkheads, rate limiting, timeouts, or fallback patterns — "spec the caching strategy", "define retry policy for X", "document circuit breaker settings", "plan the resilience patterns", "how should we cache Y", "write a resilience spec". Produces a markdown spec covering cache topology, TTLs, invalidation strategy, retry/backoff config, circuit breaker thresholds, bulkhead isolation, rate limiting, and timeout budgets per dependency.
---

# Resilience & Caching Specification Generator

## Execution Steps

1. **Extract context from the conversation.** Look for:
   - Service name(s) in scope
   - External dependencies (databases, HTTP services, message brokers, caches)
   - Known SLOs or latency budgets
   - Tech stack (language, framework, cache technology)
   - Known failure modes or existing incidents that motivate this spec

2. **Ask for missing information before writing.** If the service name or dependency list cannot be inferred, ask:
   - Which service(s) does this spec cover?
   - What are the external dependencies that need resilience patterns?
   - What cache technology is available (Redis, Memcached, in-process)?
   - Are there existing SLOs or latency budgets to constrain timeout values?

3. **Write the file** to `docs/architecture/resilience-<service-name>.md`. Substitute all real values — do not leave placeholder text in the output.

4. **After writing**, confirm the file path and flag any decisions that require an ADR:
   - Cache technology choice (if not already decided)
   - Retry library or resilience framework (e.g. Polly, Resilience4j, Tenacity)
   - Any non-standard bulkhead or rate-limit topology

---

## Rules to Apply While Writing

- Every outbound network call (HTTP, DB, queue) must define: timeout, retry policy, and circuit breaker.
- Retry applies only to transient, idempotent operations. Non-idempotent writes must NOT be retried without an idempotency key.
- Exponential backoff with full jitter is the default retry strategy. Linear or fixed backoff requires explicit justification.
- Cache is read-through only — the database is always authoritative. Never serve stale data after a confirmed write.
- No PII, tokens, or credentials in shared caches without column-level encryption. Cache keys must be namespaced: `<service>:<entity>:<id>`.
- TTL is mandatory on every cache entry. "No TTL" is never acceptable.
- Bulkheads isolate high-latency or unreliable dependencies from the critical path.
- Rate limiting protects the service from overload; it is separate from the client-side retry policy.
- Fallback behaviour (default value, cached stale, degraded response) must be defined for every non-critical dependency.

---

## Output Format

Write a file at `docs/architecture/resilience-<service-name>.md` with this content, all values filled from context:

# Resilience & Caching Specification — [ServiceName]

**Status:** Draft
**Date:** [today's date]
**Owner:** [team name or "TBD"]
**Covers:** [comma-separated list of services if more than one]

---

## 1. Scope & Objectives

**Services in scope:** [service names]

**Goals:**
- [e.g. Limit blast radius of downstream failures]
- [e.g. Reduce DB read load by X% via caching]
- [e.g. Meet p99 < 500ms SLO under dependency degradation]

**Non-goals:**
- [e.g. This spec does not cover async event retry — see event spec]

---

## 2. Dependency Inventory

List every outbound dependency for each service in scope.

| # | Dependency | Type | Criticality | Idempotent? | Notes |
|---|---|---|---|---|---|
| 1 | [ServiceName / DB / Cache] | [HTTP / SQL / NoSQL / Cache / MQ] | [Critical / Non-critical] | [Yes / No] | [e.g. "read-only"] |

**Criticality definition:**
- **Critical** — service cannot serve its primary function without this dependency. No fallback available.
- **Non-critical** — service degrades gracefully when unavailable. A fallback or default response exists.

---

## 3. Timeout Budget

Total end-to-end latency budget: **[e.g. 2000ms]** (derived from SLO p99 target).

| Dependency | Timeout | Justification |
|---|---|---|
| [Dependency] | [ms] | [e.g. p99 measured at 120ms; 300ms gives 2.5× headroom] |

> Rule: no outbound call may omit an explicit timeout. Default HTTP client timeout (30s) is not acceptable for individual calls — set per-call.

---

## 4. Retry Policy

| Dependency | Max attempts | Backoff strategy | Jitter | Retry-on | Do NOT retry |
|---|---|---|---|---|---|
| [Dependency] | [N] | [Exponential, base [X]ms, cap [Y]ms] | [Full jitter] | [5xx, timeout, connection error] | [400–499, non-idempotent writes without idempotency key] |

**Standard defaults (override per dependency as needed):**
- Max attempts: 3 (initial + 2 retries)
- Backoff: exponential, base 100ms, cap 2000ms
- Jitter: full jitter (random value in [0, computed_backoff])
- Retry-on: connection timeout, 502, 503, 504
- Never retry: 400, 401, 403, 404, 409, non-idempotent writes

**Idempotency contract for retried writes:**

| Operation | Idempotency mechanism |
|---|---|
| [POST /orders] | [Idempotency-Key header; server deduplicates within 24h] |

---

## 5. Circuit Breaker

| Dependency | Library | Open threshold | Half-open probes | Reset timeout | Fallback |
|---|---|---|---|---|---|
| [Dependency] | [e.g. Polly / Tenacity / Resilience4j] | [50% failure rate over last 10 calls] | [1 probe request] | [30s] | [e.g. return cached value / 503 with Retry-After] |

**State transitions:**
- **Closed** → normal operation. Failures are counted.
- **Open** → all calls fail fast. Fallback is invoked immediately.
- **Half-open** → one probe request allowed through. Success closes; failure reopens.

**Alerting:** Circuit breaker state changes must emit a structured log event and a `circuit_breaker_state_changes_total` metric (labels: `service`, `dependency`, `state`).

---

## 6. Bulkhead Isolation

Isolate high-latency or unreliable dependencies into separate thread/connection pools to prevent cascading failures onto the critical path.

| Dependency | Isolation type | Pool size / concurrency limit | Queue depth | Behaviour on saturation |
|---|---|---|---|---|
| [Dependency] | [Thread pool / Semaphore / Connection pool] | [N] | [M or "no queue"] | [Reject with 503 / fallback] |

---

## 7. Rate Limiting

### Inbound (protecting this service)

| Scope | Algorithm | Limit | Window | Response on breach |
|---|---|---|---|---|
| [Per-client / Per-IP / Global] | [Token bucket / Sliding window] | [N requests] | [per second / minute] | [429 Too Many Requests + Retry-After header] |

### Outbound (respecting downstream limits)

| Dependency | Known limit | Client-side throttle | Behaviour on 429 |
|---|---|---|---|
| [Dependency] | [N req/s or "unknown"] | [Yes / No — limit to X req/s] | [Back off using Retry-After header; count as retry] |

---

## 8. Caching Strategy

### Cache topology

**Technology:** [e.g. Redis 7 (shared cluster) / in-process LRU / Memcached]
**Pattern:** [Cache-aside / Read-through / Write-through / Write-behind]

> Default: cache-aside. Read-through and write-through require explicit justification.

### Cache entries

| Cache key pattern | Entity | TTL | Invalidation trigger | Max stale allowed | PII? |
|---|---|---|---|---|---|
| `<service>:<entity>:<id>` | [EntityName] | [e.g. 300s] | [On write / On event / Expiry only] | [e.g. 0s — no stale served after write / e.g. 60s for non-critical reads] | [Yes — encrypted / No] |

**Invalidation rules:**
- Invalidate on confirmed write (update-then-invalidate). Never serve stale after a confirmed write to the DB.
- Event-driven invalidation: [describe if cache is invalidated via domain events, or "N/A"]
- Cache stampede mitigation: [e.g. probabilistic early expiration / mutex lock on miss / "N/A"]

### Cache failure behaviour

| Scenario | Behaviour |
|---|---|
| Cache unavailable on read | Fall through to DB. Log WARN. Do not propagate cache error to caller. |
| Cache unavailable on write | Write to DB only. Invalidate key if possible. Log WARN. |
| Cache miss (cold start) | [e.g. Populate from DB and store. Or: return DB result directly for first N seconds.] |

---

## 9. Fallback Catalogue

Define the fallback for every non-critical dependency.

| Dependency | Failure scenario | Fallback behaviour | Acceptable degradation |
|---|---|---|---|
| [Dependency] | [Timeout / Circuit open / 5xx] | [e.g. Return last cached value / Return empty list / Serve static default] | [e.g. Feature Y disabled; user sees message "temporarily unavailable"] |

Critical dependencies have no fallback — they return an error to the caller.

---

## 10. Observability

### Metrics (Prometheus)

| Metric name | Type | Labels | Description |
|---|---|---|---|
| `http_client_requests_total` | Counter | `service`, `dependency`, `status_code` | Outbound HTTP calls by result |
| `http_client_request_duration_seconds` | Histogram | `service`, `dependency` | Outbound HTTP latency |
| `retry_attempts_total` | Counter | `service`, `dependency`, `attempt` | Retry attempts per call |
| `circuit_breaker_state_changes_total` | Counter | `service`, `dependency`, `state` | Circuit breaker transitions |
| `cache_hits_total` | Counter | `service`, `cache_key_prefix` | Cache hits |
| `cache_misses_total` | Counter | `service`, `cache_key_prefix` | Cache misses |
| `cache_errors_total` | Counter | `service`, `operation` | Cache read/write failures |
| `rate_limiter_rejected_total` | Counter | `service`, `scope` | Requests rejected by rate limiter |

### Alerts

| Alert | Condition | Severity | Action |
|---|---|---|---|
| High retry rate | `retry_attempts_total` rate > [N]/min for [dependency] | Warning | Investigate dependency health |
| Circuit breaker open | `circuit_breaker_state_changes_total{state="open"}` > 0 | Critical | Page on-call; check dependency |
| Cache error rate | `cache_errors_total` rate > [N]/min | Warning | Check cache cluster health |
| Rate limit breach | `rate_limiter_rejected_total` rate > [N]/min | Warning | Review client traffic patterns |

---

## 11. ADR Checklist

These decisions require a `/spec-adr` before implementation:

- [ ] Cache technology selection (if not already documented)
- [ ] Resilience library choice (Polly / Tenacity / Resilience4j / custom)
- [ ] Non-standard retry strategy (if not exponential backoff + jitter)
- [ ] Bulkhead topology that departs from defaults
- [ ] Any decision to accept stale cache data beyond 0s after a confirmed write

---

## 12. Links

- Service spec: [docs/architecture/service-<service-name>.md]
- API spec: [docs/api/<service-name>-api.md]
- ADRs: docs/adr/
- Observability plan: [docs/architecture/service-<service-name>.md#5-observability-plan]
- Runbook — cache failure: docs/runbooks/<service-name>-cache-failure.md
- Runbook — circuit breaker: docs/runbooks/<service-name>-circuit-breaker.md
