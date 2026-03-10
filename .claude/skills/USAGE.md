# Skills Usage Guide

---

## Specification Skills

These skills write real files to `docs/`. Each skill gathers information from the conversation, asks for anything missing, then writes the document directly.

### Execution order

```
/spec-system             ← start here for a new platform or multi-service domain
├── /spec-adr            ← one per significant decision (run before implementation)
├── /spec-service        ← one per service
│   ├── /spec-api        ← one per service with a REST API
│   ├── /spec-event      ← one per domain event the service publishes
│   ├── /spec-resilience ← caching, retry, circuit breakers, bulkheads, rate limiting
│   ├── /spec-cicd       ← CI pipeline stages, tooling, quality gates, artifact strategy
│   └── /spec-deployment ← deployment strategy, promotion gates, rollback, feature flags
```

For a **single new service** (no system design needed):

```
/spec-adr → /spec-service → /spec-api + /spec-event + /spec-resilience + /spec-cicd + /spec-deployment
```

---

### `/spec-system`

**Invoke:** When designing a new platform, domain, or multi-service system.
**Writes:** `docs/architecture/system-<name>.md`
**Output includes:** service map, dependency graph, data flows, event topology, cross-cutting concerns (auth, tracing, resilience), STRIDE threat model outline, and a checklist of every downstream spec to create.
**After running:** use the checklist in section 9 to drive the remaining specs.

---

### `/spec-service`

**Invoke:** When defining or redesigning a single microservice.
**Writes:** `docs/architecture/service-<name>.md`
**Output includes:** bounded context, hexagonal layer breakdown, external dependencies, data ownership and PII table, full observability specification (health endpoints with response schema, RED + USE metrics, OTel distributed tracing, structured logging fields, SLOs, burn-rate alerting, dashboards, on-call), security requirements, ADR checklist.
**After running:** run `/spec-api` for the REST surface, `/spec-event` per published event, `/spec-resilience` for caching and retry policy, `/spec-cicd` for the pipeline, `/spec-deployment` for deployment strategy, `/spec-adr` for each flagged decision.

---

### `/spec-api`

**Invoke:** When designing the REST API surface of a service.
**Writes:** `docs/api/<service-name>-api.md`
**Output includes:** all endpoints with method, path, request body, response shape, status codes, validation rules. Versioning, envelope format, pagination, idempotency, and async operation patterns applied automatically.
**Requires:** service name and at least one resource or operation to be known.

---

### `/spec-event`

**Invoke:** When defining a domain event or async message contract.
**Writes:** `docs/events/<event-name>-spec.md`
**Output includes:** payload fields table, standard headers (eventId, traceParent, etc.), delivery contract, DLQ strategy, ordering guarantee, versioning plan, contract checklist.
**Requires:** event name (past-tense verb), producer service, and payload fields.

---

### `/spec-adr`

**Invoke:** When recording a significant architecture decision before implementation.
**Writes:** `docs/adr/NNNN-<decision-title>.md` (auto-numbered)
**Output includes:** context, decision (single direct statement), alternatives considered with rejection reasons, consequences (positive, negative, neutral).
**Triggers:** new service, new data store, new messaging tech, new external dependency, breaking contract change, departure from standard patterns.
**Note:** status starts as `Proposed`. Once confirmed, change to `Accepted`. Accepted ADRs are immutable — supersede with a new ADR, never edit.

---

### `/spec-cicd`

**Invoke:** When defining the CI/CD pipeline for a service.
**Writes:** `docs/cicd/<service-name>-pipeline.md`
**Output includes:** pipeline stage order (lint → type-check → unit tests → build → integration tests → security scan → publish), tooling table, per-stage pass criteria and failure actions, quality gates summary, secret management rules, SBOM, pipeline observability and notifications, config file locations.
**Requires:** service name, CI platform, and container/artifact registry.
**After running:** run `/spec-deployment` for the deployment strategy, `/spec-adr` for significant tooling choices.

---

### `/spec-deployment`

**Invoke:** When defining how a service is deployed, promoted across environments, and rolled back.
**Writes:** `docs/cicd/<service-name>-deployment.md`
**Output includes:** environment topology, deployment strategy (canary / blue/green / rolling), resource config, zero-downtime and graceful shutdown config, DB migration sequencing, promotion gates per environment, automated rollback triggers and procedure, feature flag plan, release notes template, post-deploy verification checklist, runbook links.
**Requires:** service name and orchestration platform. SLOs help define rollback thresholds.
**After running:** run `/spec-adr` for deployment strategy choice, `/spec-resilience` if health check thresholds are not yet defined.

---

### `/spec-resilience`

**Invoke:** When defining or reviewing caching strategies, retry policies, circuit breakers, bulkheads, rate limiting, timeouts, or fallback patterns for a service or set of services.
**Writes:** `docs/architecture/resilience-<service-name>.md`
**Output includes:** dependency inventory with criticality, timeout budget per call, retry policy (backoff + jitter + idempotency rules), circuit breaker thresholds and fallbacks, bulkhead isolation config, inbound/outbound rate limiting, cache topology (key pattern, TTL, invalidation strategy, stampede mitigation, failure behaviour), metrics catalogue, alert definitions, ADR checklist.
**Requires:** service name and list of external dependencies. SLOs or latency budgets are helpful but not required.
**After running:** run `/spec-adr` for any flagged decisions (cache technology, resilience library, non-standard retry strategy).

---

## Test Skills

These skills load testing rules and constraints into context. Invoke them before writing or reviewing tests of that type.

### Quick reference

| Skill               | Use when                                                                    |
| ------------------- | --------------------------------------------------------------------------- |
| `/test-unit`        | Writing unit tests, mocking dependencies, checking naming or coverage       |
| `/test-integration` | Writing integration tests with real DBs or HTTP services via Testcontainers |
| `/test-contract`    | Writing or verifying Pact consumer/provider contracts                       |
| `/test-e2e`         | Writing Playwright end-to-end tests against staging                         |
| `/test-perf`        | Writing load tests with locust or k6, setting SLA thresholds                |
| `/test-security`    | Configuring SAST/DAST, reviewing security scan setup                        |

---

### `/test-unit`

**Stack:** Python `pytest` + `pytest-cov` · .NET `xUnit` + `Moq` + `coverlet`
**Key rules loaded:**

- Test pyramid principles and independence rules
- AAA structure (Arrange → Act → Assert), one assertion concept per test
- Naming: `test_<what>_<condition>_<expected>` / `Method_Condition_Expected`
- Mock all external dependencies — never call real services
- Coverage ≥ 80% on business logic
- Test data: factories (`factory_boy` / `AutoFixture`), no production data, obviously fake values

---

### `/test-integration`

**Stack:** Python `pytest` + `httpx` + `testcontainers-python` · .NET `xUnit` + `WebApplicationFactory` + `Testcontainers`
**Key rules loaded:**

- Containerised dependencies only — no shared or external test environments
- DB isolated per run: migrated fresh, torn down after, never reused between runs
- Cover DB CRUD/transactions, external HTTP calls, broker publish/consume
- Test full request/response including middleware, auth, validation, error handling
- Include 400/401/403/404/422/500 scenarios — not just happy path

---

### `/test-contract`

**Stack:** Python `pact-python` · .NET `PactNet` · Pact Broker
**Key rules loaded:**

- Consumer-Driven Contract Testing (CDC): consumer defines, provider verifies
- Contract tests verify interaction _shape_ (structure, types) — not business logic or infrastructure
- Provider CI must run contract verification on every build
- Breaking a contract blocks the provider deploy
- Consumer mock must reflect realistic provider behaviour — it becomes a binding contract

---

### `/test-e2e`

**Stack:** Python `playwright` · .NET `Microsoft.Playwright`
**Key rules loaded:**

- Critical user journeys only — fewer, stable, high-value tests
- Run against fully deployed staging — never mock, never run against production
- Page Object Model (POM) required — no raw selectors in test files
- Select by `data-testid` — never by CSS class or DOM position

---

### `/test-perf`

**Stack:** Python `locust` · .NET `k6` or `NBomber`
**Key rules loaded:**

- Define pass/fail criteria before running: p95 latency, max error rate, min throughput
- Baseline required before first production promotion
- Performance regression > 20% vs baseline blocks promotion
- Run against staging with production-like data volume — never against production
- Isolate the environment during runs

---

### `/test-security`

**Stack:** Python `bandit` + `safety` · .NET `Semgrep` + `dotnet-security-scan` · OWASP ZAP
**Key rules loaded:**

- SAST on every PR — findings must be resolved or risk-accepted before merge
- DAST against staging on every release candidate — never against production
- Dependency vulnerability scan — block on HIGH or CRITICAL findings
- Never commit test credentials — use env vars or secrets manager
- Security test results published as CI artifacts for audit
