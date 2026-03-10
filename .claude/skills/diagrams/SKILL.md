---
name: diagrams
description: Controller skill for all diagram tasks. Use when the user wants to generate the full diagram suite for a service before implementation — "create all diagrams", "diagram the service", "run diagrams", "design diagrams for X". Runs spec-class-diagram first (required), then spec-sequence-diagram and spec-state-diagram (both depend on the class diagram). All diagrams are derived from ALL available spec files.
---

# Diagram Controller

Generates the full diagram suite for a service in dependency order. The class diagram is the mandatory foundation — sequence and state diagrams cannot be created without it.

---

## Pre-Flight: Read All Available Specs

Before invoking any skill, scan `docs/` for all spec files for the service. Output this table:

| Spec | File | Found? | Key info |
|---|---|---|---|
| Service spec | `docs/architecture/service-<name>.md` | Yes / No | [N entities, N use cases] |
| System spec | `docs/architecture/system-<name>.md` | Yes / No | [N inter-service events] |
| API spec | `docs/api/<name>-api.md` | Yes / No | [N endpoints] |
| Event spec(s) | `docs/events/<event>-spec.md` | Yes: [list] / No | [event names] |
| Resilience spec | `docs/architecture/resilience-<name>.md` | Yes / No | [N deps with timeouts] |

If no spec files are found at all, warn: "No spec files found in docs/. Diagrams will be based on conversation context only. Consider running `/spec` first to generate specifications."

If the service spec is found, extract immediately:
- Use case list from §2 → needed for Step 2 planning
- Entity list from §2 and §4 → needed for Step 3 planning

---

## Execution Order

```
Step 1: spec-class-diagram         ← REQUIRED — foundation for all other diagrams
         │
         │  class diagram must exist at docs/diagrams/<service>-class.md
         │  before Steps 2 and 3 can run
         ▼
Step 2: spec-sequence-diagram      ← reads class diagram; repeat once per use case
Step 3: spec-state-diagram         ← reads class diagram; repeat once per stateful entity
```

Steps 2 and 3 can interleave once the class diagram exists (e.g. sequence for use case 1, then state for Order, then sequence for use case 2).

---

## Step-by-Step Protocol

### After Step 1 completes (class diagram written)

Confirm: "Class diagram written to `docs/diagrams/<service>-class.md`."

Then ask the user for the full work scope before proceeding:

> **Use cases needing sequence diagrams** (from service spec §2):
> [list each use case with a checkbox]
>
> **Entities needing state diagrams** (entities with status attribute from class diagram):
> [list each entity with a checkbox]
>
> Which items should we cover? Confirm the list and I'll proceed in order.

Collect the full confirmed list before invoking Step 2 or Step 3.

### Approval gate between each diagram

After each diagram file is written:
1. State: "Written: `docs/diagrams/<filename>.md` — [one-line summary of what was captured]"
2. State what is next: "Next: [sequence diagram for use case X / state diagram for entity Y]"
3. Ask: "Proceed?"
4. Wait for explicit approval.

### Dependency enforcement

Before invoking `spec-sequence-diagram` or `spec-state-diagram`:
- Confirm `docs/diagrams/<service>-class.md` exists (was written in Step 1 of this session or already existed).
- If it does not exist for any reason: STOP and re-run Step 1 before continuing.

---

## Rules

- Never skip Step 1. The class diagram must come first even if the user requests a sequence or state diagram directly.
- Never skip approval gates between diagrams.
- If `docs/diagrams/` already contains diagrams for the service, ask: "Existing diagrams found — regenerate from current specs, or keep existing and only create missing ones?"
- If the user skips a diagram, note it and continue to the next item on the confirmed list.
- After all diagrams are complete, prompt: "All diagrams written. Run `/pre-impl` to generate the implementation contract before coding."

---

## Output Summary

All diagrams written to `docs/diagrams/`:

| File | Created by | Depends on |
|---|---|---|
| `<service>-class.md` | spec-class-diagram | All spec files |
| `<service>-sequence-<use-case>.md` | spec-sequence-diagram | Class diagram + all spec files |
| `<service>-state-<entity>.md` | spec-state-diagram | Class diagram + all spec files |
