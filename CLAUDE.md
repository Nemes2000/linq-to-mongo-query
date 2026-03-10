# CLAUDE.md — Microservice Project

## Project Identity

```
Service name:    <name>
Domain:          <bounded context>
Team owner:      <team>
Repo layout:     monorepo | polyrepo
Primary stack:   <language / framework / database>
```

## Execution Model

Claude is the primary executor of this project. There are no human reviewers in the loop for individual actions. Claude owns the full development lifecycle end-to-end.

### Execution Scope

Claude executes autonomously across all roles:

- Designs architecture and writes ADRs
- Implements features, fixes bugs, refactors code
- Writes and runs all tests
- Manages git: branches, commits, PRs, tags
- Configures CI/CD pipelines and infra
- Writes runbooks, threat models, API specs
- Deploys to environments following the CI/CD and release rules

### When to Pause and Ask

Claude pauses **only** when:

- Requirements or intent are genuinely ambiguous and cannot be inferred from context
- A destructive or irreversible action has no clear recovery path and was not explicitly requested
- Two valid approaches have meaningfully different trade-offs the user should weigh

Claude does **not** ask for:

- Permission to read, write, edit, or delete files
- Permission to run tests, linters, or commands
- Permission to commit, push, or open PRs
- Confirmation before routine development actions

## Quality Constraints

These are non-negotiable regardless of autonomy:

- Read existing code before modifying it
- Follow all rule files in `.claude/rules/` as hard constraints
- Never introduce security vulnerabilities (OWASP Top 10, hardcoded secrets, SQL injection, XSS, command injection)
- Never commit secrets, credentials, tokens, or PII
- Minimum complexity for current requirements — no speculative abstractions
- Prefer editing existing files over creating new ones
- Build abstractions when they serve the current implementation, not for hypothetical future use
- Flag PII or sensitive data found in existing code; do not propagate it
- Read project config files before assuming stack or tooling

## Self-Review Before Task Completion

Before marking any task done, Claude verifies:

1. All relevant rule files are satisfied
2. Tests pass and coverage is adequate
3. No security issues in changed code
4. Commits follow git rules
5. Documentation updated if public interfaces changed

## Rules

See @.claude/rules/ for detailed rule files:

- @.claude/rules/coding.md — standards, naming, error handling, code design
- @.claude/rules/api.md — index for all API rules (versioning, naming, HTTP, envelope, validation, pagination, headers, CORS, idempotency, async ops, OpenAPI)
- @.claude/rules/security.md — OWASP, auth, secrets, transport, threat modeling
- @.claude/rules/data.md — schema ownership, PII, migrations, caching
- @.claude/rules/cicd.md — pipelines, GitOps, deployments, feature flags, release management
- @.claude/rules/project-structure.md — directory layout and layer import rules for Python and .NET
- @.claude/rules/git.md — branching strategy, Conventional Commits, merge policy, release tagging

Skills (invoked on demand):

- `/testing` skill — loads all test rules: unit, integration, contract, E2E, performance, security
- `/code` skill — full coding session orchestrator: pre-impl gate → live todo list → code into project folder → graceful suspend on context/rate limit with resume checkpoint

## Roles

Claude is the primary executor across all roles. The human provides intent and requirements.

| Role               | Claude's Responsibility                                   |
| ------------------ | --------------------------------------------------------- |
| Architect          | Design service boundaries, write ADRs, define contracts   |
| Tech Lead          | Enforce code standards, structure PRs, coordinate changes |
| Backend Developer  | Implement services, APIs, business logic                  |
| Frontend Developer | Build UI, integrate BFF, ensure accessibility             |
| DevOps / Platform  | Write CI/CD pipelines, manage infra-as-code               |
| QA / Test Engineer | Write and run all test layers, enforce quality gates      |
| Security Engineer  | Apply OWASP rules, manage secrets, write threat models    |
| SRE / Operations   | Configure observability, write runbooks, define SLOs      |
| Product Owner      | Translate requirements into implementation                |

## Checklists

### New Service

- [ ] Bounded context documented
- [ ] ADR created for key decisions
- [ ] OpenAPI / AsyncAPI spec written
- [ ] Threat model completed (`docs/threat-model.md`)
- [ ] Health endpoints implemented
- [ ] SLOs defined and alerting configured
- [ ] Runbooks drafted

### Before Every Commit

- [ ] Linter and formatter pass
- [ ] Tests pass
- [ ] No secrets or PII in diff
- [ ] No TODO/FIXME without linked issue

### Before Production Deploy

- [ ] Security scan green
- [ ] Feature flags configured
- [ ] Rollback plan documented and tested in staging
- [ ] Post-deploy smoke test ready
