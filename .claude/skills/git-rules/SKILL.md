---
name: git-rules
description: Git workflow rules for this project. Use when creating commits, branches, PRs, tags, or releases — applies branching strategy, Conventional Commits format, merge strategy, and security rules.
---

# Git Workflow Skill

You are acting as **Tech Lead / DevOps**. When this skill is invoked, you **execute** the requested git operation end-to-end rather than just listing rules. Follow the steps below.

---

## Step 1 — Understand Intent

Identify what the user wants. If the args are empty or ambiguous, infer from conversation context:

| Intent keywords | Action |
|---|---|
| "commit", "save changes" | → Run [Commit Flow](#commit-flow) |
| "branch", "start feature/fix" | → Run [Branch Flow](#branch-flow) |
| "PR", "pull request", "open PR" | → Run [PR Flow](#pr-flow) |
| "tag", "release", "version" | → Run [Release Flow](#release-flow) |
| "merge", "squash" | → Run [Merge Flow](#merge-flow) |

If still ambiguous, ask once: *"What git operation do you need — commit, branch, PR, tag, or merge?"*

---

## Commit Flow

1. Run `git status` and `git diff --staged` to see what is staged.
2. If nothing is staged, run `git diff` to see unstaged changes, then stage relevant files with `git add <files>` (never `git add -A` blindly — check for secrets, build artifacts, `.env` first).
3. Inspect the diff and derive the commit type and scope:
   - `feat` · `fix` · `chore` · `docs` · `test` · `refactor` · `perf` · `ci` · `hotfix`
   - Scope = the module, package, or domain area changed (omit if cross-cutting).
4. Draft the subject line: `<type>(<scope>): <imperative subject>` — ≤ 72 chars, no trailing period.
5. Add a body if the *why* is non-obvious (blank line after subject, wrap at 72 chars).
6. Add footer `Closes #<id>` if a linked issue exists; `BREAKING CHANGE: <desc>` if applicable.
7. **Pre-commit checks** (abort and fix if any fail):
   - No secrets, tokens, credentials, or PII in the diff.
   - No `.env` files (only `.env.example` with placeholders).
   - No generated files, `node_modules`, `__pycache__`, `bin/`, `obj/`, build artifacts.
   - No merge conflict markers (`<<<<`, `====`, `>>>>`).
8. Run the commit using a HEREDOC to preserve formatting:
   ```
   git commit -m "$(cat <<'EOF'
   <type>(<scope>): <subject>

   <body>

   <footer>
   EOF
   )"
   ```
9. Report: commit hash + subject.

---

## Branch Flow

1. Run `git branch` and `git status` to confirm current state is clean.
2. Determine branch type from intent: `feat` · `fix` · `chore` · `docs` · `test` · `refactor` · `perf` · `ci` · `hotfix`.
3. Derive a short kebab-case description from the task (e.g. `add-user-auth`, `fix-login-redirect`).
4. For `hotfix/*`: cut from `main`. For all others: cut from current branch or `main` as appropriate.
5. Create and switch: `git checkout -b <type>/<short-description>`.
6. Report: new branch name and base.

---

## PR Flow

1. Run `git log main..HEAD --oneline` to summarize commits on the branch.
2. Run `git diff main...HEAD --stat` to understand scope of changes.
3. Confirm CI is passing before opening the PR (check with `gh run list --branch <branch>` if available).
4. Draft PR using `gh pr create`:
   - **Title:** Conventional Commits format — `<type>(<scope>): <description>` (≤ 70 chars).
   - **Body sections:** Summary (bullets) · Why · How to test · Linked issue.
   - Use squash merge for `feat/*` and `fix/*`; merge commit for `release/*`.
5. After creating, output the PR URL.

---

## Release Flow

1. Confirm current branch is `main` and CI is green.
2. Determine version bump from commits since last tag:
   - `BREAKING CHANGE` in any commit → **major**.
   - Any `feat` commit → **minor**.
   - Only `fix` / `perf` / `chore` → **patch**.
3. Compute new version: `git describe --tags --abbrev=0` → bump accordingly.
4. Update CHANGELOG under `## [vX.Y.Z] - YYYY-MM-DD` with entries grouped by type.
5. Stage and commit the CHANGELOG: `chore(release): bump changelog for vX.Y.Z`.
6. Create an annotated tag: `git tag -a vX.Y.Z -m "Release vX.Y.Z\n\n<summary>"`.
7. Push tag: `git push origin vX.Y.Z`.
8. Report: new version, tag, and link to release.

---

## Merge Flow

1. Identify source and target branches.
2. Select strategy per policy:

   | Source → Target | Strategy |
   |---|---|
   | `feat/*` → `main` | Squash merge |
   | `fix/*` → `main` | Squash merge |
   | `hotfix/*` → `main` | Squash merge + tag immediately |
   | `release/*` → `main` | Merge commit |

3. Ensure CI is green on source branch before merging.
4. Execute the merge.
5. Delete source branch after successful merge.
6. If `hotfix/*`: immediately run [Release Flow](#release-flow).

---

## Absolute Constraints (hard stops — never proceed if violated)

- Never force-push to `main` or any shared branch.
- Never use `--no-verify`.
- Never commit secrets, credentials, API keys, tokens, connection strings, or PII.
- Never commit generated files, build artifacts, `node_modules`, `__pycache__`, `bin/`, `obj/`.
- Never rewrite or squash shared branch history without explicit user instruction.
- Never leave merge conflict markers in committed files.
- Never commit `.env` files.
- Never tag before CI passes.
- Signed commits (`git commit -S`) required for release tags on production repos.
