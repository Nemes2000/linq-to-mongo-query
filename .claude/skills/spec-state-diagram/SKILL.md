---
name: spec-state-diagram
description: Generates a Mermaid state diagram for a domain entity lifecycle and writes it to docs/diagrams/. REQUIRES the class diagram to exist first. Triggers when an entity has meaningful states — "state diagram for X", "lifecycle of Y entity", "what states does Z have", "order states", "status transitions for X". Reads the class diagram plus ALL available specs — state names from the class diagram, transition triggers from domain methods, side effects from event specs, guard conditions from service spec invariants.
---

# State Diagram Generator

## Execution Steps

### Step 1 — Hard dependency check: class diagram

Read `docs/diagrams/<service-name>-class.md`.

- **If not found:** STOP. Output:
  > Class diagram not found at `docs/diagrams/<service-name>-class.md`.
  > Run `/spec-class-diagram` first — state diagrams use its entity names, state attribute names, and method signatures as transition triggers.
- **If found:** extract for the target entity:
  - Exact class name (used for file naming and diagram title)
  - Status/state attribute name and its type (enum name → state values)
  - All domain methods (lifecycle methods become transition triggers: `place()`, `cancel()`, `confirm()`, etc.)
  - Any domain events the entity publishes (become side effects on transitions)

### Step 2 — Read all available specs

Read every spec file available for the service:

**From service spec (`docs/architecture/service-<name>.md`):**
- §2 Domain invariants and use cases → which states allow which commands (guard conditions)
- §2 Key use cases → which commands arrive and cause transitions
- §4 Data Ownership → if entity has soft delete (`deleted_at`) → maps to a terminal state

**From event spec(s) (`docs/events/*-spec.md`):**
- For each event published by the target entity → becomes `/ SideEffect` on the transition that triggers it
- For each event consumed that causes a state change → becomes an external trigger on a transition
- Event name → exact label used in the diagram (from class diagram `<<DomainEvent>>` names)

**From API spec (`docs/api/<name>-api.md`):**
- Each command endpoint → confirm which state(s) it is valid in and which state it transitions to
- HTTP 422 rules → inform guard conditions (e.g. "cannot cancel if already shipped")

**From sequence diagram(s) (`docs/diagrams/<service>-sequence-*.md`) if they exist:**
- Confirm state transitions triggered in each flow
- Confirm which events are published after transitions

### Step 3 — Identify the entity

If the target entity is not specified, list all entities from the class diagram that have a status/state attribute and ask which one to diagram.

### Step 4 — Write the diagram

Write the file to `docs/diagrams/<service-name>-state-<entity-kebab>.md`. Use exact state values, method names, and event names from the class diagram and specs — no invented values, no generic placeholders.

### Step 5 — Confirm and list next steps

After writing:
- Note which sequence diagrams reference this entity's state transitions
- Suggest `/spec-sequence-diagram` for any use case that transitions this entity if that sequence diagram doesn't exist yet
- Suggest `/pre-impl` when all diagrams are complete

---

## Rules to Apply While Drawing

- **State names from class diagram.** The entity's status attribute type (enum) provides the exact state names. Use them as-is — no renaming.
- **Transition triggers from class diagram methods.** Domain methods on the entity become transition trigger labels (e.g. `Order.place()` → trigger `PlaceOrder`). If a method name is a verb, the trigger uses its command form.
- **Events consumed as external triggers.** If an event from the event spec causes a state change (e.g. `PaymentConfirmed` event → `Pending → Confirmed`), it appears as the trigger label.
- **Side effects are domain event class names.** Every `/ SideEffect` annotation uses the exact `<<DomainEvent>>` class name from the class diagram (e.g. `/ OrderPlaced`).
- **Guard conditions from service spec invariants.** If a transition is only valid under conditions stated in the service spec, annotate with `[condition]` using domain language.
- **No orphan states.** Every state reachable from `[*]` must have at least one outbound transition or be terminal.
- **Terminal states lead to `[*]`.** At least one terminal state (e.g. `Cancelled`, `Completed`, `Expired`).
- **Transition label format:** `TriggerName [guard] / SideEffectEvent`
  - All three parts are optional except TriggerName.
- **PascalCase** for all state names and trigger names.
- **Domain language only.** No DB values, no integers, no infrastructure terms in state names.

---

## Output Format

Write a file at `docs/diagrams/<service-name>-state-<entity>.md`:

# State Diagram — [ServiceName]: [EntityName]

**Status:** Draft
**Date:** [today's date]
**Service:** [service-name]
**Entity:** [EntityName — from class diagram]
**State attribute:** `[attribute_name]: [EnumTypeName]` — from class diagram
**Aggregate root:** [Yes / No — if No, name the aggregate root]

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/[service]-class.md` | Entity name, state attribute, transition methods, event names |
| Service spec | `docs/architecture/service-[name].md` | Invariants, guard conditions, use cases |
| Event spec(s) | `docs/events/[event]-spec.md` | Published event names for side effects; consumed events as triggers |
| API spec | `docs/api/[name]-api.md` | Command endpoints, validation rules → guard conditions |
| Sequence diagrams | `docs/diagrams/[service]-sequence-*.md` | Cross-reference transition confirmation |

---

## State Machine

```mermaid
stateDiagram-v2
    [*] --> [InitialStateFromEnum] : [CreateCommandFromClassDiagram]

    [InitialStateFromEnum] --> [NextStateFromEnum] : [MethodNameFromClassDiagram] [guard from service spec]
    note right of [InitialStateFromEnum]
        [Invariant from service spec that applies in this state]
    end note

    [NextStateFromEnum] --> [AnotherStateFromEnum] : [ConsumedEventFromEventSpec] / [PublishedEventFromClassDiagram]
    [NextStateFromEnum] --> [TerminalStateFromEnum] : [CancelMethodFromClassDiagram] [guard condition] / [CancelledEventFromClassDiagram]

    [AnotherStateFromEnum] --> [TerminalStateFromEnum] : [CompleteMethodFromClassDiagram] / [CompletedEventFromClassDiagram]

    [TerminalStateFromEnum] --> [*]
```

---

## State Reference

| State | Enum value | Business meaning | Entry side effect | Valid commands |
|---|---|---|---|---|
| [StateName] | `[EnumValue from class diagram]` | [What this state means in business terms] | [Event published on entry — from event spec, or "none"] | [Methods from class diagram valid in this state] |

---

## Transition Reference

| From | To | Trigger | Guard | Side effect |
|---|---|---|---|---|
| [State] | [State] | [MethodName or EventName] | [condition from service spec, or "none"] | [DomainEvent class name from class diagram, or "none"] |

---

## Invariants

- [Business rule from service spec §2 that prevents invalid transitions]
- [State that once left cannot be re-entered]
- [Any time-driven transitions — e.g. auto-expires after N hours if state = X]

---

## Notes

- **Related sequence diagrams:** [list sequence diagram files where this entity transitions]
- **Consumed events:** [list external events that trigger transitions, with producer service]
- **Compensating actions:** [if a transition can be compensated/reversed and how]
