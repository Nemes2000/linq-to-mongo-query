# Deployment Strategy Specification — LinqToMongoDB

**Status:** Draft
**Date:** 2026-03-08
**Owner:** TBD
**Orchestration:** NuGet package release — no server infrastructure
**GitOps tool:** GitHub Actions (pipeline-driven; no ArgoCD/Flux — library has no running instances)

> **Context:** "Deployment" for a NuGet library means publishing a versioned `.nupkg` to a package feed and verifying consumers can install and use it. There are no servers, pods, or containers to deploy. The concepts from the deployment rules template are adapted accordingly throughout this document.

---

## 1. Environment Topology

| Environment | Feed | Purpose | Deploy trigger | Approval required |
|---|---|---|---|---|
| dev | GitHub Packages (`*-dev.*` pre-release) | Fast feedback; confirms the package builds, installs, and basic tests pass | Auto on every merge to `main` | No |
| staging | NuGet.org (`*-rc.*` pre-release, e.g. `1.2.3-rc.1`) | Consumer validation; RC packages are installable by early adopters and internal teams for integration testing | Auto after dev smoke tests pass | No |
| production | NuGet.org (stable, e.g. `1.2.3`) | Public stable release consumed by all NuGet.org users | Manual gate — annotated tag applied after green staging + QA sign-off | Yes — release owner |

**Promotion path:** `dev → staging → production`. No skipping environments (per CI/CD rules).

**Environment parity:** the `.nupkg` artifact promoted through all three environments is bit-for-bit identical — only the version suffix changes (`-dev.*` → `-rc.*` → stable). The same signed package file published to GitHub Packages as dev is re-signed and re-published to NuGet.org for staging/production. No rebuilding from source at promotion time.

---

## 2. Release Strategy

**Strategy:** Forward-only incremental release via SemVer. No in-place replacement of published packages.

NuGet.org does not support deletion of published package versions. The equivalent of "rollback" is:

1. **Unlist** the bad version via the NuGet.org unlist API — it becomes invisible to `dotnet add package` version resolution but remains downloadable by consumers who have pinned it.
2. **Publish a patch** (`1.2.4`) that reverts or fixes the regression immediately.

This is analogous to a blue/green release: the "blue" (previous stable) version remains available; the bad version is made invisible; the patch becomes the new "green".

**Zero-downtime contract:** Consumers pinned to a previous stable version are unaffected by any new release as long as SemVer is respected. Non-breaking changes (minor/patch) never require consumer action. This replaces the server-side zero-downtime requirement.

**Breaking changes** (SemVer major bump) are treated as high-risk releases and require:
- RC pre-release on NuGet.org for a minimum of 7 days before stable publish
- Migration guide published in `CHANGELOG.md` and `docs/migration/vN-to-vN+1.md`
- Rollback plan reviewed and tested against a consumer project in staging

**Feature flags:** not applicable for a library. API surface changes use SemVer major bump. High-risk internal behaviour changes use `LinqToMongoDbOptions` opt-in flags (e.g. `IncludeValuesInDiagnostics`) rather than an external flag service.

---

## 3. Promotion Gates

### dev → staging (auto)

| Gate | Tool | Pass criteria |
|---|---|---|
| Full CI pipeline green | GitHub Actions | All stages 1–6 pass on the `main` push run |
| Dev smoke test passes | GitHub Actions post-publish job | `dotnet add package LinqToMongoDB --prerelease` succeeds in a fresh project; minimal query executes against Testcontainers MongoDB |
| No HIGH/CRITICAL CVE | Trivy + `dotnet list package --vulnerable` | 0 findings (already enforced in stage 5) |

### staging → production (manual gate)

| Gate | Tool | Pass criteria |
|---|---|---|
| RC published and soak time elapsed | Manual check | RC (`*-rc.*`) has been on NuGet.org for ≥ 3 days (≥ 7 days for major releases) |
| Staging smoke test passes | GitHub Actions | Same smoke test as dev, run against the RC package version from NuGet.org |
| Integration test matrix green | GitHub Actions | Both driver-2x and driver-3x rows pass against the RC package |
| DAST | N/A — library has no HTTP surface | Not applicable |
| Manual QA sign-off | GitHub Environment protection rule | Release owner approves in GitHub Environments (`production` environment requires explicit approval) |
| Security scan clean | Semgrep + Trivy SARIF | 0 unacknowledged HIGH/CRITICAL findings |
| No active P1/P2 incidents in consumer-reported issues | GitHub Issues | No open `severity:critical` issues against the RC |
| Change freeze clear | `docs/cicd/freeze-windows.md` | No active freeze window; exception requires release owner approval |

---

## 4. Rollback Procedure

NuGet.org does not support package deletion. The rollback procedure is:

### Step 1 — Unlist the bad version

```bash
# Unlist via NuGet.org API (requires NUGET_API_KEY with unlist permission)
curl -X DELETE \
  "https://www.nuget.org/api/v2/package/LinqToMongoDB/<bad-version>" \
  -H "X-NuGet-ApiKey: $NUGET_API_KEY"
```

Effect: `dotnet add package LinqToMongoDB` without a version pin will no longer resolve the bad version. Consumers who have already restored the bad version and have it in their package cache are unaffected — they must explicitly downgrade.

### Step 2 — Publish a patch release

Create a patch (or hotfix) release using the normal promotion path with an expedited gate:

```bash
# On main, after reverting or fixing the regression
git tag -a v1.2.4 -m "Hotfix v1.2.4 — revert <change> causing <issue>"
git push origin v1.2.4
```

The release workflow runs the full CI pipeline on the tag. After all gates pass, the patch is published to NuGet.org.

### Step 3 — Notify consumers

Publish a GitHub Security Advisory or GitHub Release note documenting:
- Which versions are affected
- The nature of the regression
- Upgrade instructions (`dotnet add package LinqToMongoDB --version 1.2.4`)
- Downgrade instructions for consumers who cannot upgrade immediately

### Rollback SLO

| Step | Target time |
|---|---|
| Version unlisted on NuGet.org | < 30 minutes from regression confirmed |
| Patch published to NuGet.org | < 4 hours for functional regression; < 24 hours for non-critical regression |
| Consumer notification posted | < 1 hour from version unlist |

### What cannot be rolled back

- Published package bytes — NuGet.org retains them even after unlist
- Consumers who have already pinned the bad version in `packages.lock.json` must manually update
- SBOM and security scan artefacts — retained permanently as part of the release audit trail

---

## 5. Post-Deploy Verification

Runs automatically as a GitHub Actions job immediately after every environment promotion.

### Smoke test — package install and execute

```bash
# Create a throwaway .NET project, install the package, run a minimal query
mkdir /tmp/linq-smoke-test && cd /tmp/linq-smoke-test

dotnet new console --framework net8.0
dotnet add package LinqToMongoDB --version $PUBLISHED_VERSION --source $FEED_URL

# Run the smoke test assembly (checked in at tests/LinqToMongoDB.SmokeTests/)
dotnet run --project $WORKSPACE/tests/LinqToMongoDB.SmokeTests/ \
  -- --package-version $PUBLISHED_VERSION \
     --mongo-connection-string $MONGO_CONNECTION_STRING
```

**Smoke test covers (minimum):**
- Package installs without NuGet restore errors
- `AsLinqQueryable()` extension method is resolvable on `IMongoCollection<T>`
- A `Where + OrderBy + Take + ToListAsync` query executes and returns results
- A `CountAsync` query executes and returns a non-negative integer
- A `NotSupportedLinqOperatorException` is thrown for an out-of-scope operator (`Join`)
- `MongoTranslator.Filter<T>()` returns a non-null `FilterDefinition<T>`

**Pass criteria:** all smoke test assertions pass, exit code 0.

**Failure action:**
- Dev smoke test fails → block staging promotion; alert team.
- Staging smoke test fails → block production gate; alert release owner.
- Post-production smoke test fails → trigger rollback procedure (unlist + patch).

### Key metrics to monitor after production publish

| Signal | Source | Watch window | Alert threshold |
|---|---|---|---|
| NuGet.org download error rate | NuGet.org package statistics | 24h post-publish | Spike in download failures (package corrupt/unavailable) |
| GitHub Issues — new `bug` label | GitHub Issues | 48h post-publish | Any new issue referencing the new version |
| NuGet.org package validation status | NuGet.org package page | 30 min post-publish | Must show "Available" — not "Validating" or "Failed validation" |

---

## 6. Release Notes & Change Management

**Required for every NuGet.org (staging + production) publish:**

```
Release: LinqToMongoDB v[semver]
Date: [YYYY-MM-DD HH:MM UTC]
Commit: [sha]
Risk level: [Low | Medium | High]
  Low    = patch / non-breaking fix
  Medium = minor / new operators or options
  High   = major / breaking API change

What changed:
- [entries from CHANGELOG.md, generated by git-cliff from Conventional Commits]

Breaking changes (if any):
- [list removed/renamed types, methods, or changed behaviours]
- Migration guide: docs/migration/vN-to-vN+1.md

Rollback steps:
1. dotnet add package LinqToMongoDB --version [previous-stable-version]
2. If unlisting is needed: raise issue with release owner immediately

Post-publish checks:
- [ ] Smoke tests passed (GitHub Actions job)
- [ ] NuGet.org package page shows "Available"
- [ ] SBOM attached to GitHub Release
- [ ] CHANGELOG.md updated and committed
- [ ] No new bug reports within 24h
```

**CHANGELOG generation:**
```bash
git cliff --tag v1.2.3 --output CHANGELOG.md
git add CHANGELOG.md
git commit -m "chore: update CHANGELOG for v1.2.3"
git tag -a v1.2.3 -m "Release v1.2.3"
```

**Change freeze:** documented in `docs/cicd/freeze-windows.md`. No NuGet.org publish during a freeze. Exceptions require documented approval from the release owner stored in the GitHub Release description.

**Major releases (SemVer MAJOR bump):**
- RC soak period: ≥ 7 days on NuGet.org as `*-rc.*`
- Migration guide published before RC
- Rollback plan for the migration reviewed in a staging consumer project
- Explicit GitHub Release announcement with migration guide link

---

## 7. Feature Flags

Feature flags are not used for a NuGet library in the traditional sense. The equivalent mechanisms are:

| Mechanism | When used | Example |
|---|---|---|
| SemVer MAJOR bump | Breaking API changes | Removing a public method, changing a method signature |
| `LinqToMongoDbOptions` opt-in property | Behaviour changes that consumers must explicitly enable | `IncludeValuesInDiagnostics`, future `EnableExperimentalOperators` |
| Pre-release NuGet suffix | Soft launch / early adopter validation | `1.2.3-rc.1` on NuGet.org |
| GitHub Feature Flags (issue/discussion) | Gathering feedback on proposed API before implementing | Opened as GitHub Discussion before any code is written |

No external flag service (LaunchDarkly, Unleash) is used. Kill switches for external integrations are not applicable — the library makes no external calls itself.

---

## 8. Runbooks

| Scenario | Runbook |
|---|---|
| Post-production smoke test fails | docs/runbooks/linq-to-mongodb-rollback.md |
| CVE found in published package | docs/runbooks/linq-to-mongodb-security-patch.md |
| NuGet.org package validation fails | docs/runbooks/linq-to-mongodb-nuget-validation-failure.md |
| Consumer reports regression | docs/runbooks/linq-to-mongodb-consumer-regression.md |

---

## 9. ADR Checklist

No new ADRs are required for this deployment strategy. All relevant decisions are covered:

- ✅ **Forward-only release + unlist-as-rollback** — follows NuGet.org platform constraints; no alternative mechanism exists for true rollback. Decision is forced by the platform, not a design choice.
- ✅ **Manual gate for production** — required by CI/CD rules ("Production: manual gate — green staging + QA sign-off + security scan").
- ✅ **Annotated tags only** — enforced by CI/CD rules and the release workflow guard step.
- ✅ **SemVer major bump instead of feature flags** — documented in API spec (versioning policy) and service spec.

---

## 10. Links

- CI pipeline spec: [docs/cicd/linq-to-mongodb-pipeline.md](docs/cicd/linq-to-mongodb-pipeline.md)
- Service spec: [docs/architecture/service-linq-to-mongodb.md](docs/architecture/service-linq-to-mongodb.md)
- Resilience spec: [docs/architecture/resilience-linq-to-mongodb.md](docs/architecture/resilience-linq-to-mongodb.md)
- API versioning policy: [docs/api/linq-to-mongodb-api.md#11-versioning-policy](docs/api/linq-to-mongodb-api.md)
- ADRs: [docs/adr/](docs/adr/)
- CI/CD rules: [.claude/rules/cicd.md](.claude/rules/cicd.md)
- Change freeze windows: docs/cicd/freeze-windows.md
