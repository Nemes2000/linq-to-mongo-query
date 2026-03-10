---
name: spec-deployment
description: Generates a deployment strategy specification document in docs/cicd/ and writes it to disk. Triggers when defining or documenting how a service is deployed, promoted, and rolled back — "spec the deployment strategy", "define how we deploy X", "document the rollback plan", "what deployment strategy should we use", "plan the release process", "write a deployment spec", "how do we promote between environments". Produces a markdown spec covering environment topology, promotion gates, deployment strategy (blue/green, canary, rolling), rollback triggers and procedures, feature flags, database migration sequencing, zero-downtime requirements, and post-deploy verification.
---

# Deployment Strategy Specification Generator

## Execution Steps

1. **Extract context from the conversation.** Look for:
   - Service name
   - Environment topology (dev / staging / production or custom names)
   - Orchestration platform (Kubernetes / ECS / App Service / bare VMs)
   - Deployment strategy preference (canary, blue/green, rolling)
   - Database migration approach
   - Feature flag tooling
   - SLOs that constrain rollback triggers

2. **Ask for missing information before writing.** If service name or orchestration platform cannot be inferred, ask:
   - What is the service name?
   - What orchestration platform runs this service (Kubernetes, ECS, other)?
   - What environments are in the promotion path?
   - Are there existing SLOs that should drive automated rollback thresholds?

3. **Write the file** to `docs/cicd/<service-name>-deployment.md`. Substitute all real values — do not leave placeholder text in the output.

4. **After writing**, confirm the file path and flag:
   - Run `/spec-adr` for deployment strategy choice (canary vs blue/green) if not yet decided
   - Run `/spec-resilience` if health check thresholds and circuit breaker config are not yet defined
   - Ensure rollback procedure is scheduled for a staging drill before first production use

---

## Rules to Apply While Writing

- No in-place big-bang deploys for user-facing services. Use canary or blue/green.
- Database migrations run before the application deploy. Migration must be backward-compatible with the previous app version (expand-contract pattern).
- Zero-downtime deployments required. Graceful shutdown: drain in-flight requests before terminating instances.
- Automated rollback triggers must be defined with numeric thresholds, not subjective criteria.
- Rollback procedure must be tested in staging before every major release.
- Feature flags required for high-risk or large-surface-area releases. Flags managed externally — not hardcoded.
- Every production deployment has release notes: what changed, risk level, rollback steps.
- No production deploy without a green staging run + passing smoke tests.
- Post-deploy smoke tests run immediately after every environment promotion.

---

## Output Format

Write a file at `docs/cicd/<service-name>-deployment.md` with this content, all values filled from context:

# Deployment Strategy Specification — [ServiceName]

**Status:** Draft
**Date:** [today's date]
**Owner:** [team name or "TBD"]
**Orchestration:** [e.g. Kubernetes (EKS) / AWS ECS / Azure App Service / bare VMs]
**GitOps tool:** [e.g. ArgoCD / Flux / none — pipeline-driven]

---

## 1. Environment Topology

| Environment | Purpose | Deploy trigger | Approval required |
|---|---|---|---|
| dev | Integration testing, fast feedback | Auto on merge to `main` | No |
| staging | QA, contract tests, DAST, load tests | Auto after dev smoke tests pass | No |
| production | Live traffic | Manual gate after staging sign-off | Yes — [role or team] |

**Promotion path:** `dev → staging → production`. No skipping environments.

**Environment parity:** staging must mirror production configuration (same image, same secrets structure, same resource limits). Config differences are limited to environment-specific values (URLs, feature flag states).

---

## 2. Deployment Strategy

**Strategy:** [Canary / Blue-Green / Rolling — choose one and justify below]

### Option A — Canary *(if selected)*

| Phase | Traffic % | Duration | Promotion criteria |
|---|---|---|---|
| Initial canary | 5% | [e.g. 10 min] | Error rate < [0.1%], p99 latency < [500ms] |
| Expanded canary | 25% | [e.g. 10 min] | Same thresholds |
| Full promotion | 100% | — | Same thresholds |

**Automated rollback:** triggered if error rate or latency exceeds thresholds at any phase.
**Manual override:** on-call can abort and roll back at any phase via [e.g. ArgoCD UI / CLI command].

### Option B — Blue/Green *(if selected)*

- Two identical environments (blue = current, green = new version) run simultaneously.
- Traffic switched atomically via [e.g. load balancer rule / Ingress annotation / ALB target group swap].
- Old version kept warm for [e.g. 15 minutes] after cutover to enable instant rollback.
- Rollback: re-point traffic to blue. Takes < [60s].
- Teardown of old version: [e.g. after 24h or after rollback window expires].

### Option C — Rolling *(if selected — only for non-user-facing or batch services)*

- Replace instances incrementally: [e.g. 25% at a time, wait for health checks].
- Max unavailable: [e.g. 1 pod / 25%].
- Max surge: [e.g. 1 pod / 25%].
- Rollback: re-deploy previous image tag. Rolling rollback follows the same incremental pattern.

---

## 3. Resource Configuration

### Kubernetes *(if applicable)*

| Parameter | Value | Justification |
|---|---|---|
| `replicas` (production) | [N] | [e.g. N-zone HA; tolerate loss of 1 AZ] |
| `replicas` (staging) | [N] | [cost: lower than prod] |
| `requests.cpu` | [e.g. 250m] | [measured baseline] |
| `requests.memory` | [e.g. 512Mi] | [measured baseline] |
| `limits.cpu` | [e.g. 1000m] | [burst headroom] |
| `limits.memory` | [e.g. 1Gi] | [OOM guard] |
| `terminationGracePeriodSeconds` | [e.g. 30] | [drain window] |

**Pod Disruption Budget:** `minAvailable: [N]` — prevents cluster operations from taking the service below minimum capacity.

**Topology spread:** pods spread across [e.g. 3 availability zones] using `topologySpreadConstraints`.

---

## 4. Zero-Downtime & Graceful Shutdown

**Requirement:** zero-downtime deployments across all environments.

**Graceful shutdown sequence:**
1. Pod receives `SIGTERM`.
2. Application stops accepting new connections.
3. In-flight requests are drained for up to [`terminationGracePeriodSeconds`] seconds.
4. Application exits cleanly. Any incomplete requests are returned to the client with a retriable error.

**Readiness probe:** `GET /health/ready` — pod is only added to load balancer rotation after returning `200`. Response must include checks for: [list each dependency checked, e.g. DB connection, cache connection].
**Liveness probe:** `GET /health/live` — no dependency checks. Pod is restarted if this fails.

| Probe | Path | Initial delay | Period | Failure threshold |
|---|---|---|---|---|
| Readiness | `/health/ready` | [e.g. 10s] | [e.g. 5s] | [e.g. 3 failures] |
| Liveness | `/health/live` | [e.g. 30s] | [e.g. 10s] | [e.g. 3 failures] |

---

## 5. Database Migration Sequencing

**Rule:** migrations always run before the application binary is deployed. The new migration must be backward-compatible with the previous app version.

**Migration pattern:** expand-contract for all destructive changes (column rename, type change, drop):
1. **Expand** — add the new column/table alongside the old one. Deploy migration.
2. **Migrate** — deploy the new app version that writes to both old and new. Backfill data.
3. **Contract** — remove the old column/table in a subsequent migration after all app versions are upgraded.

**Migration tool:** [Alembic (Python) / EF Core Migrations (.NET)]

**Pre-deploy migration job:**
```
[e.g. kubectl run migration-job --image=$IMAGE:$SHA -- alembic upgrade head]
```

**Failure handling:** if the migration job fails, the application deploy is aborted. No partial deploys.

**Rollback:** forward-only migrations in production. Rollback path is a new compensating migration, not reverting the applied migration.

---

## 6. Promotion Gates

### dev → staging

| Gate | Tool | Pass criteria |
|---|---|---|
| CI pipeline green | [CI platform] | All stages pass including security scan |
| Smoke tests pass | [e.g. pytest smoke / curl healthcheck] | [e.g. all critical paths return 2xx] |

### staging → production

| Gate | Tool | Pass criteria |
|---|---|---|
| All staging smoke tests pass | [smoke test runner] | 100% pass |
| Contract tests pass | [Pact Broker] | All provider verifications green |
| DAST scan clean | [e.g. OWASP ZAP] | No HIGH/CRITICAL findings |
| Load test baseline met | [e.g. locust / k6] | p99 < [500ms], error rate < [0.1%] at [N] RPS |
| Manual QA sign-off | [team or role] | Explicit approval in [e.g. GitHub Environment / Jira ticket] |
| No active SEV1 or SEV2 incidents | [incident tracker] | Production is stable before deploy |

---

## 7. Automated Rollback

**Rollback is triggered automatically within [10] minutes of deploy if any of the following are detected:**

| Metric | Threshold | Measurement window |
|---|---|---|
| Error rate | > [1%] above pre-deploy baseline | [5 min] rolling |
| p99 latency | > [20%] above pre-deploy baseline | [5 min] rolling |
| Health check failure | Readiness probe fails on > [N]% of pods | [3 min] |
| Crash loop | Pod restart count > [3] within [5 min] | — |

**Rollback procedure:**
1. Automated rollback re-deploys the previous image tag (`[image]:[previous-sha]`).
2. Database state is not rolled back (forward-only). If a migration caused the failure, a compensating migration is applied.
3. On-call is paged immediately when automated rollback is triggered.
4. Root cause must be identified before next deploy attempt.

**Manual rollback command:**
```
[e.g. kubectl rollout undo deployment/<service-name> -n <namespace>]
[e.g. argocd app set <app> --revision <previous-sha> && argocd app sync <app>]
```

**Rollback SLO:** full rollback complete within [5] minutes of trigger.

---

## 8. Feature Flags

**Required for:** high-risk releases, large surface-area changes, new integrations with external services, A/B experiments.

**Flag service:** [e.g. LaunchDarkly / Unleash / custom service]
**Flag config location:** [e.g. LaunchDarkly dashboard / flags.yaml in repo]

| Flag name | Controls | Default (off) | Rollout plan | Kill switch? |
|---|---|---|---|---|
| `[flag-name]` | [feature or integration] | `false` | [e.g. 5% → 25% → 100% over 3 days] | [Yes / No] |

**Kill switch flags required for all new external service integrations.** If the integration fails in production, the flag is toggled off without a deploy.

**Flag lifecycle:** flags must be cleaned up (removed from code and flag service) within [e.g. 2 sprints] of full rollout. Long-lived flags require documented justification.

---

## 9. Release Notes & Change Management

**Required for every production deployment:**

```
Release: [service-name] v[semver]
Date: [YYYY-MM-DD HH:MM UTC]
Commit: [sha]
Risk level: [Low / Medium / High]

What changed:
- [bullet points from PR descriptions / CHANGELOG]

Dependencies changed:
- [upstream service version changes, if any]

Rollback steps:
1. [kubectl rollout undo / argocd rollback command]
2. [any manual steps if DB migration involved]

Post-deploy checks:
- [ ] Smoke tests pass
- [ ] Key business metrics stable (orders/min, error rate)
- [ ] On-call monitoring dashboard reviewed
```

**Change freeze:** no production deploys during freeze windows defined in [team calendar / on-call schedule]. Exceptions require [e.g. VP Engineering approval].

**Major releases** (semver MAJOR bump): rollback plan must be reviewed and tested in staging before deploy window opens.

---

## 10. Post-Deploy Verification

**Immediately after every environment promotion:**

| Check | How | Pass criteria |
|---|---|---|
| Health endpoints | `GET /health/live` and `/health/ready` | 200 within 2s |
| Critical API paths | [Smoke test suite] | All return expected status codes |
| Key business metrics | [Prometheus / dashboard] | Within [±10%] of pre-deploy baseline |
| Error rate | [APM / Prometheus] | No spike vs baseline |
| Log stream | [Loki / CloudWatch / ELK] | No unexpected ERROR entries |

**Synthetic monitoring:** continuous checks against [e.g. critical user journeys] run every [1 min] in production via [e.g. Datadog Synthetics / Grafana k6 Cloud / custom probe].

---

## 11. Runbooks

| Scenario | Runbook |
|---|---|
| Rollback triggered | docs/runbooks/[service-name]-rollback.md |
| Migration failure | docs/runbooks/[service-name]-migration-failure.md |
| Health check degraded post-deploy | docs/runbooks/[service-name]-health-degraded.md |
| Feature flag kill-switch activation | docs/runbooks/[service-name]-feature-flag-disable.md |

---

## 12. ADR Checklist

These decisions require a `/spec-adr` before implementation:

- [ ] Deployment strategy selection (canary vs blue/green vs rolling)
- [ ] GitOps tooling choice (ArgoCD, Flux, pipeline-driven)
- [ ] Feature flag service choice
- [ ] Any deviation from standard promotion path (dev → staging → production)
- [ ] Any decision to accept downtime during deployment

---

## 13. Links

- CI pipeline spec: [docs/cicd/<service-name>-pipeline.md] — run `/spec-cicd` to generate
- Service spec: [docs/architecture/service-<service-name>.md]
- Resilience spec: [docs/architecture/resilience-<service-name>.md] — run `/spec-resilience` to generate
- ADRs: docs/adr/
- CI/CD rules: .claude/rules/cicd.md
- Incident response runbook: docs/runbooks/incident-response.md
