---
name: spec-cicd
description: Generates a CI/CD pipeline specification document in docs/cicd/ and writes it to disk. Triggers when defining or documenting the CI/CD pipeline for a service — "spec the pipeline for X", "define CI stages", "document the build pipeline", "what should CI look like for this service", "write a cicd spec", "plan the pipeline". Produces a markdown spec covering pipeline stages, tooling, artifact strategy, quality gates, security scanning, environment promotion gates, secret management in CI, and pipeline observability.
---

# CI/CD Pipeline Specification Generator

## Execution Steps

0. **Load git conventions.** Read `.claude/rules/git.md` to load the project's branching strategy, Conventional Commits format, merge policy, and release tagging rules. The pipeline spec must reflect these conventions — trigger branches, tag format, merge strategy, and enforcement rules all derive from that rule file.

1. **Extract context from the conversation.** Look for:
   - Service name and primary stack (language, framework)
   - CI platform (GitHub Actions, GitLab CI, Jenkins, Azure Pipelines, etc.)
   - Container registry
   - Artifact strategy (container image, package, binary)
   - Known quality gates (coverage thresholds, lint rules)
   - Security scanning tools already in use
   - Promotion environments (dev / staging / production or custom)

2. **Ask for missing information before writing.** If service name or CI platform cannot be inferred, ask:
   - What is the service name and primary language/framework?
   - Which CI platform is used?
   - What is the container/artifact registry?
   - What environments does the pipeline promote through?

3. **Write the file** to `docs/cicd/<service-name>-pipeline.md`. Substitute all real values — do not leave placeholder text in the output.

4. **After writing**, confirm the file path and flag:
   - Run `/spec-deployment` if the deployment strategy is not yet specified
   - Run `/spec-adr` for any significant tooling choices made in this spec (CI platform, registry, SAST tool)

---

## Rules to Apply While Writing

- Pipeline stages run in strict order: lint → type-check → unit tests → build → integration tests → security scan → publish artifact. No skipping.
- Every stage must pass before the next runs. No optional stages in the critical path.
- Artifacts are immutable and tagged with git commit SHA. Never use `latest` in production.
- Secrets are never logged, echoed, or embedded in artifacts. Always injected via CI secret store.
- Container images are scanned on every build. HIGH/CRITICAL CVEs block the pipeline.
- CI runs on every PR and every push to `main`. No exceptions.
- SAST runs on every PR. DAST runs against staging on every release candidate.
- Supply chain: CI action/step versions pinned by SHA, not by tag.
- SBOMs generated and attached to every release artifact.
- All pipeline config lives in version control — no manual pipeline edits via UI.

---

## Output Format

Write a file at `docs/cicd/<service-name>-pipeline.md` with this content, all values filled from context:

# CI/CD Pipeline Specification — [ServiceName]

**Status:** Draft
**Date:** [today's date]
**Owner:** [team name or "TBD"]
**CI platform:** [e.g. GitHub Actions / GitLab CI / Jenkins]
**Stack:** [language] / [framework]
**Registry:** [container/artifact registry URL or "TBD"]

---

## 1. Pipeline Overview

**Trigger events:**

- Pull request opened / updated → run full CI pipeline (lint through security scan)
- Push to `main` → run full CI pipeline + publish artifact + promote to dev
- Scheduled (nightly) → [dependency audit / DAST / load test — or "none"]
- Manual → [production deploy gate or "none"]

**Stage order (all stages blocking — failure stops the pipeline):**

```
lint → type-check → unit-tests → build → integration-tests → security-scan → publish → [promote]
```

---

## 2. Tooling

| Concern                 | Tool                                                            | Version / config ref                        |
| ----------------------- | --------------------------------------------------------------- | ------------------------------------------- |
| Lint                    | [e.g. ruff / dotnet format / eslint]                            | [version or config file]                    |
| Type check              | [e.g. mypy / roslyn / tsc]                                      | [config file]                               |
| Unit test runner        | [e.g. pytest / xUnit / jest]                                    | [config file]                               |
| Build                   | [e.g. docker build / dotnet publish]                            | [Dockerfile path]                           |
| Integration test runner | [e.g. pytest + testcontainers / xUnit + Testcontainers]         | [config file]                               |
| SAST                    | [e.g. bandit + semgrep / Semgrep]                               | [ruleset]                                   |
| Dependency audit        | [e.g. pip-audit / dotnet list package --vulnerable / npm audit] | [threshold: HIGH blocks]                    |
| Container scan          | [e.g. Trivy / Snyk]                                             | [threshold: HIGH/CRITICAL blocks]           |
| DAST                    | [e.g. OWASP ZAP]                                                | [runs against staging on release candidate] |
| SBOM generator          | [e.g. syft / CycloneDX]                                         | [format: SPDX / CycloneDX]                  |

---

## 3. Stage Definitions

### Stage 1 — Lint

**Runs on:** every PR + every push to `main`

**Commands:**

```
[e.g. ruff check . / dotnet format --verify-no-changes]
```

**Pass criteria:** zero lint errors. Warnings are allowed but reviewed in PR.
**Failure action:** block PR merge. No suppressions without documented reason in code.

---

### Stage 2 — Type Check

**Runs on:** every PR + every push to `main`

**Commands:**

```
[e.g. mypy src/ / dotnet build --no-restore]
```

**Pass criteria:** zero type errors.
**Failure action:** block PR merge.

---

### Stage 3 — Unit Tests

**Runs on:** every PR + every push to `main`

**Commands:**

```
[e.g. pytest tests/unit/ --cov=src --cov-fail-under=80]
```

**Pass criteria:**

- All tests pass
- Coverage ≥ [80]% on business logic modules
- No skipped tests without linked issue

**Failure action:** block PR merge. Coverage drop blocks merge even if tests pass.

---

### Stage 4 — Build

**Runs on:** every PR + every push to `main`

**Commands:**

```
[e.g. docker build -t $REGISTRY/$IMAGE:$COMMIT_SHA .]
```

**Artifact:** `[registry]/[image]:[commit-sha]`
**Dockerfile:** `[path/to/Dockerfile]`

**Image requirements:**

- Non-root user
- Minimal base image ([e.g. python:3.12-slim / mcr.microsoft.com/dotnet/aspnet:8.0])
- No secrets in ENV or image layers
- Read-only filesystem where possible

**Failure action:** block publish. Image is never pushed if build fails.

---

### Stage 5 — Integration Tests

**Runs on:** every PR + every push to `main`

**Commands:**

```
[e.g. pytest tests/integration/ / dotnet test tests/IntegrationTests/]
```

**Infrastructure:** Testcontainers — real DB, broker, and dependent services spun up per run.
**Pass criteria:** all tests pass. No shared test environments.
**Failure action:** block publish.

---

### Stage 6 — Security Scan

**Runs on:** every PR + every push to `main`

#### SAST

**Tool:** [e.g. bandit + semgrep / Semgrep]
**Scope:** full source tree
**Pass criteria:** no HIGH or CRITICAL findings unacknowledged. Findings must be risk-accepted with documented justification.

#### Dependency Audit

**Tool:** [e.g. pip-audit / dotnet list package --vulnerable]
**Pass criteria:** no HIGH or CRITICAL CVEs in direct or transitive dependencies.

#### Container Image Scan

**Tool:** [e.g. Trivy]
**Scans:** OS packages + language runtime packages in the built image
**Pass criteria:** no HIGH or CRITICAL CVEs. MEDIUM reviewed within 7 days.

#### DAST (release candidates only)

**Tool:** [e.g. OWASP ZAP]
**Runs against:** staging environment after promotion
**Pass criteria:** no HIGH or CRITICAL findings. Results published as pipeline artifact.

**Failure action on any HIGH/CRITICAL:** block publish and pipeline. Alert security channel.

---

### Stage 7 — Publish Artifact

**Runs on:** push to `main` only (after all previous stages pass on PR too)

**Commands:**

```
[e.g. docker push $REGISTRY/$IMAGE:$COMMIT_SHA]
```

**Tagging convention:**

- Every build: `[image]:[commit-sha]`
- Release: `[image]:[semver-tag]` (applied after staging promotion)
- Never: `[image]:latest` in staging or production

**SBOM:** generated and attached to image manifest or stored in registry.

**Secret handling:** registry credentials injected from CI secret store. Never echoed or logged.

---

## 4. Quality Gates Summary

| Gate                         | Threshold        | Blocks   |
| ---------------------------- | ---------------- | -------- |
| Lint                         | 0 errors         | PR merge |
| Type errors                  | 0 errors         | PR merge |
| Unit test pass rate          | 100%             | PR merge |
| Unit test coverage           | ≥ [80]%          | PR merge |
| Integration test pass rate   | 100%             | Publish  |
| SAST HIGH/CRITICAL           | 0 unacknowledged | Publish  |
| Dependency CVE HIGH/CRITICAL | 0                | Publish  |
| Container CVE HIGH/CRITICAL  | 0                | Publish  |

---

## 5. Secret Management in CI

**Secret store:** [e.g. GitHub Actions Secrets / GitLab CI Variables / HashiCorp Vault]

| Secret name      | Purpose                    | Rotation frequency         |
| ---------------- | -------------------------- | -------------------------- |
| `REGISTRY_TOKEN` | Push to container registry | [e.g. 90 days / on breach] |
| `[SECRET_NAME]`  | [purpose]                  | [frequency]                |

**Rules enforced:**

- No secret appears in pipeline logs (mask all secret variables).
- No secret embedded in Dockerfile, image layer, or artifact metadata.
- Secrets scoped to the minimum environments that need them.
- Secret scanning runs on every push (block if pattern matches credential regex).

---

## 6. Pipeline Observability

**Pipeline metrics to track:**

- Build duration per stage (trend over time — flag regressions > 20%)
- Build success/failure rate per branch
- Test flakiness rate (flaky tests must be fixed or quarantined within 1 sprint)
- Security scan finding counts over time
- Time from commit to production (DORA: lead time for changes)

**Notifications:**
| Event | Channel | Recipients |
|---|---|---|
| Pipeline failure on `main` | [e.g. Slack #alerts / email] | [team or on-call] |
| HIGH/CRITICAL security finding | [e.g. Slack #security] | [security channel] |
| Production deploy success/failure | [e.g. Slack #deploys] | [team] |

---

## 7. Pipeline Config Location

| File                           | Purpose                            |
| ------------------------------ | ---------------------------------- |
| `[.github/workflows/ci.yml]`   | CI pipeline definition             |
| `[.github/workflows/cd.yml]`   | CD / promotion pipeline definition |
| `Dockerfile`                   | Container image build              |
| `[.semgrep.yml / bandit.toml]` | SAST configuration                 |
| `[trivy.yaml]`                 | Container scan configuration       |

All pipeline config is version-controlled. No manual pipeline configuration via CI UI.

---

## 8. Git Conventions

The pipeline enforces these at every stage.

**Branch strategy:**

| Branch pattern                               | CI trigger                         | Merge strategy                       |
| -------------------------------------------- | ---------------------------------- | ------------------------------------ |
| `feat/*`, `fix/*`, `chore/*`, `docs/*`, etc. | Full CI on PR                      | Squash merge into `main`             |
| `hotfix/*`                                   | Full CI on PR                      | Squash merge + immediate release tag |
| `release/*`                                  | Full CI on PR                      | Merge commit into `main`             |
| `main`                                       | Full CI + publish + promote to dev | —                                    |

**Commit format:** Conventional Commits — `<type>(<scope>): <subject>` (≤ 72 chars, no trailing period)

- Types: `feat` · `fix` · `chore` · `docs` · `test` · `refactor` · `perf` · `ci` · `hotfix`
- `BREAKING CHANGE:` footer → major version bump
- Any `feat` commit → minor bump; `fix`/`perf`/`chore` only → patch bump

**Release tagging:**

- Annotated tags only: `vX.Y.Z`
- Never tag before CI is green
- Signed commits required for release tags on production repos (`git commit -S`)
- Tag pushed immediately after release commit: `git push origin vX.Y.Z`
- CHANGELOG updated under `## [vX.Y.Z] - YYYY-MM-DD` before tagging

**Pipeline enforcement:**

- Secret scanning blocks push on credential pattern match
- CI action/step versions pinned by SHA — never by tag (supply-chain protection)
- `--no-verify` is forbidden in all pipeline scripts
- No force-push to `main` or any shared branch from CI

---

## 9. ADR Checklist

These decisions require a `/spec-adr` before finalising the pipeline:

- [ ] CI platform choice (if not already documented)
- [ ] Container registry choice
- [ ] SAST toolchain choice
- [ ] Container scanning tool choice
- [ ] Any deviation from the mandatory stage order

---

## 10. Links

- Deployment spec: [docs/cicd/<service-name>-deployment.md] — run `/spec-deployment` to generate
- Service spec: [docs/architecture/service-<service-name>.md]
- Security rules: .claude/rules/security.md
- CI/CD rules: .claude/rules/cicd.md
- Git conventions: .claude/rules/git.md
- Runbook — pipeline failure: docs/runbooks/<service-name>-pipeline-failure.md
