---
name: pre-impl
description: Pre-implementation gate. Use before writing any domain or application code — "start implementation", "implement X", "code Y feature", "ready to build Z", "pre-impl". Scans docs/diagrams/ for relevant diagrams, loads them into context, cross-checks against the service spec, and produces an implementation contract that all code must conform to. Blocks implementation if required diagrams are missing.
---

# Pre-Implementation Gate

Run this skill before writing any domain or application layer code. Its job is to load all relevant design artifacts into context and produce an explicit **implementation contract** — the authoritative list of classes, methods, state machines, and call sequences that the code must reflect.

## Execution Steps

1. **Identify the target service and feature** from the conversation context.

2. **Scan and load all specification files for the service.** Read every file that exists — all are loaded into context for the implementation session:

   Primary (required — missing ones BLOCK):
   - `docs/diagrams/<service>-class.md` — domain model, entity names, method signatures
   - `docs/diagrams/<service>-sequence-*.md` — all sequence diagrams (call order contracts)
   - `docs/diagrams/<service>-state-*.md` — all state diagrams (state machine contracts)

   Supporting (informational — missing ones WARN, never BLOCK):
   - `docs/architecture/service-<service>.md` — service spec (bounded context, layers, SLOs)
   - `docs/api/<service>-api.md` — REST API contracts (endpoint names, request/response shapes)
   - `docs/events/<service>-*.md` — domain event contracts (payload schemas, delivery guarantees)
   - `docs/architecture/<service>-resilience.md` — resilience and caching rules
   - `docs/adr/*.md` — architecture decisions relevant to this service

3. **Gap check.** For each use case listed in the service spec §2:
   - Is there a sequence diagram? If not → **BLOCK**: "Missing sequence diagram for [use case]. Run `/spec-sequence-diagram` first."
   - Is there a class diagram covering its entities? If not → **BLOCK**: "Missing class diagram. Run `/spec-class-diagram` first."
   - For each stateful entity in the class diagram: is there a state diagram? If not → **WARN**: "No state diagram for [Entity] — recommended to run `/spec-state-diagram`."
   - Is there a service spec? If not → **WARN**: "No service spec found — recommended to run `/spec-service` first."

5. **Cross-check consistency.** Verify:
   - Entity names in sequence diagrams match class diagram names exactly
   - State names in state diagrams match any status attributes in class diagram
   - Participants in sequence diagrams map to the hexagonal layers defined in service spec §2

6. **Output the implementation contract** (see format below).

7. **Declare readiness.** If no BLOCKs: output "Implementation gate: PASS — ready to implement." If BLOCKs exist: output "Implementation gate: BLOCKED — resolve issues above before coding."

---

## Rules Applied During Implementation (loaded into context)

After this skill runs, the following constraints apply for the remainder of the session:

- **Class names must match the class diagram exactly.** No renaming, no abbreviations.
- **Method signatures on domain classes must match the diagram.** If the diagram shows `place(customer_id, items)`, the code must have that method name and those parameters.
- **Sequence diagram is the call order contract.** The layer-to-layer call sequence in code must match the sequence diagram. Do not add or reorder calls without updating the diagram first.
- **State machine must be fully implemented.** Every state and transition in the state diagram must exist in code. No undocumented transitions. Invalid transitions raise a typed domain exception.
- **Divergence requires diagram update first.** If implementation reveals the design needs to change, update the diagram and get review before changing the code.
- **Diagrams are the source of truth.** If code and diagram disagree, fix the code.

---

## Output Format

Output the implementation contract to the conversation (not a file):

---

## Implementation Contract — [ServiceName]

**Date:** [today's date]
**Feature / scope:** [what is being implemented]
**Gate status:** PASS / BLOCKED

---

### Classes to Implement

From `docs/diagrams/<service>-class.md`:

| Class | Type | Key attributes | Key methods |
|---|---|---|---|
| [ClassName] | [AggregateRoot / Entity / ValueObject / DomainEvent / Interface] | [attr: type, ...] | [method(params): return] |

---

### Use Case Call Sequences

From `docs/diagrams/<service>-sequence-*.md`:

**[UseCaseName]** (`docs/diagrams/<service>-sequence-<use-case>.md`)
1. Client → API: [what]
2. API → AppService: [command/query]
3. AppService → Repository: [call]
4. AppService → Domain: [domain method]
5. AppService → Broker: [event published]
6. AppService → API: [response]

*(Repeat for each use case)*

---

### State Machines to Implement

From `docs/diagrams/<service>-state-*.md`:

**[EntityName]** (`docs/diagrams/<service>-state-<entity>.md`)

| State | Transitions out | Trigger | Guard | Side effect |
|---|---|---|---|---|
| [State] | [NextState] | [Command/Event] | [condition or none] | [DomainEvent or none] |

*(Repeat for each stateful entity)*

---

### Gaps / Warnings

- [BLOCK] Missing diagram: [description] — run [skill] to resolve
- [WARN] Recommended: [description]

---

### Layer File Map

Where each class should be implemented based on project structure rules:

| Class | Layer | File path |
|---|---|---|
| [AggregateRoot] | domain/models/ | `src/<service>/domain/models/<name>.py` |
| [ValueObject] | domain/models/ | `src/<service>/domain/models/<name>.py` |
| [DomainEvent] | domain/events/ | `src/<service>/domain/events/<name>.py` |
| [RepositoryInterface] | domain/repositories/ | `src/<service>/domain/repositories/<name>.py` |
| [CommandHandler] | application/commands/ | `src/<service>/application/commands/<name>.py` |
| [QueryHandler] | application/queries/ | `src/<service>/application/queries/<name>.py` |

---
