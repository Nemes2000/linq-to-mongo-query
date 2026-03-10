---
name: code
description: Full coding session orchestrator. Use when starting implementation — "start coding", "implement the service", "begin coding", "code it", "/code". Runs pre-impl gate, initializes a live todo list, writes a session log, codes into the project folder, and handles graceful suspension on context or rate limits.
---

# Code — Implementation Session Orchestrator

This skill drives a complete, resumable coding session from pre-implementation gate to committed code. Every session is logged to a durable file so it can be resumed exactly where it stopped.

---

## Execution Steps

### Step 1 — Pre-Implementation Gate

Run `/pre-impl` exactly as defined in `.claude/skills/pre-impl/SKILL.md`.

- If gate status is **BLOCKED**: stop here. Output the blocked items and instruct the user to resolve them before re-running `/code`.
- If gate status is **PASS**: continue to Step 2.

---

### Step 2 — Initialize Session Log and Todo List

**Create the session log file first**, before any other action:

- Path: `.claude/logs/code-<service>-<YYYY-MM-DD>.md`
- If resuming an existing session, append to the existing log — never overwrite.
- Write the Session Start entry (see Log Format section).

Then create the task list using the TaskCreate tool:

- One task per class, layer, or logical unit from the Implementation Contract.
- Use the Layer File Map from the contract to determine task granularity.
- Group tasks in this order: domain models → domain events → domain exceptions → repository interfaces → application commands/queries → infrastructure (DB, cache, messaging, HTTP) → API layer (routers, schemas, middleware) → tests → documentation updates.
- Mark tasks `in_progress` before starting them, `completed` immediately after finishing them.
- **Never delete tasks.** Completed tasks remain visible for audit and resume context.
- If a new requirement or gap is discovered during coding, create a new task immediately and log a "New Task Discovered" entry.

---

### Step 3 — Establish the Project Folder

Before writing any code:

1. Identify the target project folder from the service spec or conversation context.
2. If the folder does not exist:
   - Read `.claude/rules/project-structure.md` now (only needed when creating the skeleton).
   - Create the full directory skeleton according to the detected stack (Python or .NET).
3. Read any existing files in the folder before modifying them.
4. Load security rules now — they have no path-based auto-load and apply to everything:
   - Read `.claude/rules/security.md` once at session start.

**Do NOT pre-load other rule files.** The rule system handles context-efficient loading automatically:

| Rule file | How it loads |
|---|---|
| `coding.md` | Auto-loads when any `.py` / `.cs` source file is opened — do not read manually |
| `diagrams.md` | Auto-loads when any `domain/` or `application/` layer file is opened — do not read manually |
| `api/` rules | Auto-load when any router / controller file is opened — do not read manually |
| `data.md` | Read manually only before starting the first persistence task (DB models, repositories, migrations) |
| `git.md` | Read manually only at commit time (Step 7) |
| `project-structure.md` | Read manually only when creating the folder skeleton (Step 3.2 above) |

---

### Step 4 — Code

Execute tasks from the todo list in order.

For each task:
1. Mark the task `in_progress`.
2. Append a task-start log entry (see Log Format).
3. Read any files that will be modified before editing them.
4. If this is the first persistence-layer task (DB models, repositories, migrations): read `.claude/rules/data.md` now.
5. Implement the code, strictly following:
   - The Implementation Contract (class names, method signatures, call sequences, state machines).
   - All active rule files (auto-loaded + explicitly loaded).
   - Diagrams as source of truth — if code and diagram disagree, fix the code.
6. Mark the task `completed` immediately after it is done.
7. Append a task-complete log entry listing files written/modified.
8. If a gap or unexpected requirement is found: create a new task, append a "New Task Discovered" log entry, then continue.

**Never leave a task `in_progress` without either completing it or creating a follow-up task explaining why it was suspended.**

---

### Step 5 — Context Limit Monitoring

Monitor context usage continuously.

**At 95% context usage:**

1. Stop coding immediately — do not start any new task.
2. If a task is currently `in_progress`:
   - Commit whatever is complete so far (partial commit is acceptable).
   - Add a note to that task's description: "SUSPENDED at [file:line] — [brief reason]".
   - Leave the task marked `in_progress`.
3. Append a "Context Compaction" log entry (tasks completed so far, task being suspended).
4. Run `/compact` to compress the conversation context.
5. After compacting, restore session state by re-reading the log file (`.claude/logs/code-<service>-<YYYY-MM-DD>.md`) — do not rely on compressed conversation alone.
6. Resume from the suspended task.

---

### Step 6 — Rate Limit / Subscription Limit Handling

If the session is approaching a rate limit or subscription usage cap (signalled by slowdowns, warnings, or explicit messages):

1. **Stop gracefully before the limit is hit** — do not attempt to squeeze in more work.
2. Complete the atomic unit currently in progress (finish the current function or method if it fits; otherwise stop at the last clean line).
3. Commit all completed work with a conventional commit message.
4. Update every `in_progress` task:
   - Add a `SUSPENDED:` note with the current file and line, and a one-sentence description of what remains.
5. Append a "Suspension Checkpoint" log entry.
6. Output the **Resume Checkpoint** block (see format below).
7. Do not attempt any further tool calls after outputting the checkpoint.

---

### Step 7 — Session Complete

When all tasks are `completed`:

1. Read `.claude/rules/git.md` now (commit time — load on demand).
2. Verify all active rule files are satisfied (security always; data if persistence was involved; api rules if API layer was touched — these auto-loaded during coding).
3. Run linter and type-checker for the stack:
   - Python: `ruff check . && ruff format --check . && mypy src/`
   - .NET: `dotnet format --verify-no-changes`
4. Run unit tests: `pytest tests/unit/` or `dotnet test --filter Category=Unit`.
5. If any check fails, create a new task for each failure and resolve before marking the session done.
6. Commit all changes following `.claude/rules/git.md` (Conventional Commits, branch from `develop`).
7. Append the "Session Complete" log entry.
8. Output the session summary block (see format below).

---

## Log Format

The session log lives at `.claude/logs/code-<service>-<YYYY-MM-DD>.md`. Append entries — never overwrite.

```markdown
# Code Session Log — [ServiceName] — [YYYY-MM-DD]

## Session Start [HH:MM]
- Gate status: PASS
- Tasks created: N
- Stack: Python | .NET

## Task: [subject] [HH:MM → HH:MM]
- Files written: src/…/foo.py
- Files modified: src/…/bar.py
- Notes: [any discoveries or deviations from contract]

## New Task Discovered [HH:MM]
- Subject: [task subject]
- Reason: [why it was created mid-session]

## Context Compaction [HH:MM]
- Tasks completed so far: N
- Suspending task: [subject] at [file:line]

## Suspension Checkpoint [HH:MM]
- Reason: [context limit | rate limit | manual stop]
- Suspended task: [subject] at [file:line]
- Remaining: [one sentence]

## Session Complete [HH:MM]
- Tasks completed: N / N
- Files created: N | Files modified: N
- Lint/type-check: pass | fail
- Tests: pass | fail
- Commit: [hash] [message]
```

---

## Resume Checkpoint Format

Output this block when the session is suspended for any reason:

```
## Resume Checkpoint — [ServiceName] — [YYYY-MM-DD HH:MM]

**Reason for suspension:** [context limit | rate limit | manual stop]
**Log file:** .claude/logs/code-[service]-[YYYY-MM-DD].md
**Last completed task:** [task subject]
**Suspended task:** [task subject] — SUSPENDED at [file:line]
  Remaining work: [one sentence]

**To resume:** run `/code` and reference this checkpoint.
Re-read the log file above to restore full session state.
The todo list contains all task state — completed tasks are marked done,
suspended and pending tasks are ready to continue.
```

---

## Session Summary Format

Output this block when all tasks are complete:

```
## Session Complete — [ServiceName] — [YYYY-MM-DD HH:MM]

**Log file:** .claude/logs/code-[service]-[YYYY-MM-DD].md
**Files created:** [N]
**Files modified:** [N]
**Tasks completed:** [N]
**Tests passing:** [yes | no — details]
**Linter/type-check:** [pass | fail — details]
**Commit:** [hash] [message]
```

---

## Constraints (always active during this skill)

- Read existing files before modifying them — no blind overwrites.
- Rules with `paths:` frontmatter auto-load when their file patterns match — trust this, do not duplicate.
- Explicitly load only: `security.md` (always), `data.md` (persistence tasks), `git.md` (commit time), `project-structure.md` (skeleton creation).
- Never introduce security vulnerabilities (OWASP Top 10).
- Never commit secrets, credentials, tokens, or PII.
- Diagrams in `docs/diagrams/` are the source of truth — do not diverge.
- Minimum complexity — no speculative abstractions.
- Prefer editing existing files over creating new ones.
