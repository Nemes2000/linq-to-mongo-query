# Git Rules

## Branch Model
- Permanent: main (production, always deployable, tagged), develop (integration, all work lands here first).
- No direct commits to main or develop. Both are protected branches.

## Short-lived Branches
- feat/*, fix/*, chore/*, docs/*, refactor/*, perf/*, ci/*, test/* cut from develop, squash-merge back to develop.
- release/* cut from develop when ready to ship; bump version, CHANGELOG, release-only fixes only; merge commit into main and develop; tag on main.
- hotfix/* cut from main for emergency production fixes only; squash-merge into main and develop; tag on main immediately after.

## Commit Format
- Conventional Commits: type(scope): imperative subject, 72 chars max, no trailing period.
- Body: blank line after subject, wrap at 72 chars, explain why. Footer: Closes #id or BREAKING CHANGE: desc if applicable.

## Merge Rules
- CI must be green on source branch before merging. Delete source branch after merge.
- release/* and hotfix/* must merge into both main and develop, never only one.

## Release and Tagging
- Semver: BREAKING CHANGE footer = major; feat commit = minor; fix/perf/chore only = patch.
- Annotated and signed tags on main only (git tag -a vX.Y.Z -S). Never tag before CI passes.
- On release/*: update CHANGELOG (## [vX.Y.Z] - YYYY-MM-DD, entries grouped by type), commit as chore(release): bump changelog for vX.Y.Z, merge to main, then tag.

## Constraints
- Never force-push to main, develop, or any shared branch. Never use --no-verify.
- Never commit secrets, credentials, tokens, PII, .env, generated files, or build artifacts.
- Never leave merge conflict markers in committed files. Never rewrite shared branch history without explicit instruction.