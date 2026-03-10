---
paths:
  - ".github/workflows/**/*.yml"
  - ".gitlab-ci.yml"
  - "Jenkinsfile"
  - "**/Dockerfile*"
  - "**/docker-compose*.yml"
  - ".helm/**"
  - "**/k8s/**/*.yaml"
  - "**/charts/**/*.yaml"
  - "**/infra/**"
  - "docs/cicd/**"
---
# CI/CD Rules

## Pipeline

- Stage order is mandatory — no skipping: `lint → type-check → unit tests → build → integration tests → security scan → publish artifact`.
- Every stage must pass before the next runs. CI runs on every PR and every push to `main`. No exceptions.
- **Python:** `ruff` → `mypy` → `pytest` → `docker build` → `pytest` (integration) → `bandit` + `pip-audit` + `trivy` → push image.
- **.NET:** `dotnet format` → build → `xunit` unit → `docker build` → `xunit` integration → Semgrep + `dotnet list package --vulnerable` + `trivy` → push image.
- If `docs/cicd/<service>-pipeline.md` exists, its stage order, tooling, and quality gate thresholds override these defaults. Read it before writing pipeline config.

## Artifacts

- Immutable, tagged with git commit SHA — never `latest` in staging or production.
- Container images pushed to private registry only. No direct public image use in production.
- SBOMs generated and attached to every release artifact.

## Quality Gates (defaults — override from pipeline spec if present)

| Gate | Threshold | Blocks |
|---|---|---|
| Lint / type errors | 0 | PR merge |
| Unit test pass rate | 100% | PR merge |
| Unit test coverage | ≥ 80% | PR merge |
| Integration test pass rate | 100% | Publish |
| SAST / dep CVE HIGH/CRITICAL | 0 unacknowledged | Publish |
| Container CVE HIGH/CRITICAL | 0 | Publish |

## Environment Promotion

- Promotion path: `dev → staging → production`. No skipping.
- Dev: auto on merge to `main`. Staging: auto after dev smoke tests pass. Production: manual gate — green staging + QA sign-off + security scan.
- GitOps: all infra and config changes in version control. No manual environment changes.
- If `docs/cicd/<service>-deployment.md` exists, its environment topology and promotion gates override these defaults.

## Deployment

- User-facing services: blue/green or canary only. No big-bang in-place deploys.
- DB migrations run before app deploy — must be backward-compatible with the previous app version (expand-contract).
- Zero-downtime required. Graceful shutdown: drain in-flight requests before terminating.
- Automated rollback on: health-check failure, error rate > 1% above baseline, or p99 latency > 20% above baseline within 10 min.
- Rollback procedure tested in staging before every major release.

## Feature Flags

- Required for high-risk or large-surface-area releases. Managed in a flag service — never hardcoded.
- Kill switch flags for all new external service integrations.

## Release Management

- Semver tagging on `main` after CI passes. Annotated tags only. Never tag before CI is green.
- Every production deploy has release notes: what changed, risk level, rollback steps.
- Change freeze windows documented. No production deploy during freeze without approved exception.

## Security in CI

- Secrets never in pipeline logs, env dumps, or artifact metadata. Injected via CI secret store only.
- Container image scanning on every build — block on HIGH/CRITICAL CVEs.
- SAST on every PR. DAST against staging on every release candidate.
- CI action/step versions pinned by SHA, not tag.
- Secret scanning in CI — blocks push on credential pattern match.

## Post-Deploy Verification

- Automated smoke tests immediately after every environment promotion.
- Smoke tests cover: health endpoints, critical API paths, key integrations.
- Synthetic monitoring runs continuously in production.
