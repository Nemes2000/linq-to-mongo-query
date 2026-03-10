---
name: spec-class-diagram
description: Generates a Mermaid class diagram for a service's domain model and writes it to docs/diagrams/. Triggers when designing classes, defining a domain model, or before implementing domain entities — "class diagram for X", "design classes for Y", "what classes does Z need", "domain model for X". Reads ALL available spec files before drawing. Produces a classDiagram covering entities, value objects, aggregates, domain events, repository interfaces, relationships, and key methods — all names derived from the specs.
---

# Class Diagram Generator

## Execution Steps

### Step 1 — Read all available specs

Scan and read every spec file available for the service. List what was found:

| Spec | File | Status |
|---|---|---|
| Service spec | `docs/architecture/service-<name>.md` | Found / Not found |
| System spec | `docs/architecture/system-<name>.md` | Found / Not found |
| API spec | `docs/api/<name>-api.md` | Found / Not found |
| Event spec(s) | `docs/events/<event>-spec.md` (one per event) | Found: [list] / Not found |
| Resilience spec | `docs/architecture/resilience-<name>.md` | Found / Not found |

Extract the following from each spec that exists:

**From service spec (`docs/architecture/service-<name>.md`):**
- §1 Bounded context → bounded context name, aggregate root candidate
- §2 Hexagonal Layer Breakdown → key domain entities, value objects, use cases, repository interface names, domain methods per use case
- §4 Data Ownership → table names → entity names, PII fields, soft delete pattern

**From event spec(s) (`docs/events/*-spec.md`):**
- Event name → becomes a `<<DomainEvent>>` class
- §2 Payload Body fields → become typed attributes on the event class
- Publisher service → confirms this event originates here (not just consumed)

**From API spec (`docs/api/<name>-api.md`):**
- Each endpoint's command/action → informs domain method names (e.g. `POST /orders` → `place()` on Order aggregate)
- Request body fields → inform constructor/method parameters
- Note: API classes do NOT appear in the class diagram — domain layer only. Use this as signal only.

**From system spec (`docs/architecture/system-<name>.md`):**
- §5 Event Topology → which events cross service boundaries (integration events vs domain events)
- §2 Service Map → inter-service dependencies that may introduce value objects (e.g. shared IDs)

### Step 2 — Ask for missing information

If service name or aggregate root cannot be inferred from the specs, ask:
- What is the service name?
- What is the aggregate root entity?
- Are there any entities or value objects not captured in the specs?

Do not ask for information that can be derived from the specs already read.

### Step 3 — Write the diagram

Write the file to `docs/diagrams/<service-name>-class.md`. Use the exact names found in the specs — no invented names, no generic placeholders. All values must be substituted.

### Step 4 — Confirm and list next steps

After writing, confirm the file path and list:
- Which use cases (from service spec §2) need a sequence diagram → suggest running `/spec-sequence-diagram` for each
- Which entities have a status/state attribute → suggest running `/spec-state-diagram` for each
- Remind: sequence and state diagrams require this class diagram to exist first

---

## Rules to Apply While Drawing

- **Domain layer only.** No ORM models, HTTP clients, or framework types. Repository contracts appear as `<<interface>>` only.
- **One aggregate root per bounded context.** Mark with `<<AggregateRoot>>`. All other entities relate back to it.
- **Value objects are immutable** — `<<ValueObject>>` stereotype. No setters. Equality by value.
- **Domain events** — `<<DomainEvent>>` stereotype. Derived from event specs. Include `event_id: UUID` and `occurred_at: datetime` plus all payload fields from the spec.
- **Repository interfaces** — `<<interface>>` stereotype. Include `find_by_id` and `save` at minimum. Add query methods visible in service spec use cases.
- **Methods reflect domain behavior.** Names come from service spec use cases and API spec actions. No CRUD verbs (`save`, `update`, `delete`) on domain classes — use domain language (`place`, `cancel`, `confirm`, `expire`).
- **Attributes from data ownership.** Use field names and types from service spec §4 tables. Mark PII fields with a `# PII` comment in the Notes section.
- **PascalCase** for all class names (both Python and .NET).
- **No generic attribute names.** Never `data`, `value`, `info`, `flag` without a domain qualifier.

---

## Output Format

Write a file at `docs/diagrams/<service-name>-class.md`:

# Class Diagram — [ServiceName]

**Status:** Draft
**Date:** [today's date]
**Service:** [service-name]
**Bounded context:** [bounded context name from service spec §1]

---

## Specs Read

| Spec | File | Used for |
|---|---|---|
| Service spec | `docs/architecture/service-[name].md` | Entities, use cases, methods |
| Event spec(s) | `docs/events/[event]-spec.md` | DomainEvent classes and fields |
| API spec | `docs/api/[name]-api.md` | Method name signals |
| System spec | `docs/architecture/system-[name].md` | Integration event classification |
| Resilience spec | Not used for class diagram | — |

---

## Domain Model

```mermaid
classDiagram
    class [AggregateRootName] {
        <<AggregateRoot>>
        +UUID id
        +[type] [attribute_from_spec]
        +[status_type] status
        +[method_from_use_case]([param]: [type]) [ReturnType]
    }

    class [EntityName] {
        +UUID id
        +[type] [attribute]
        +[domain_method]([param]: [type]) [ReturnType]
    }

    class [ValueObjectName] {
        <<ValueObject>>
        +[type] [attribute]
        +is_valid() bool
    }

    class [EventNameFromSpec] {
        <<DomainEvent>>
        +UUID event_id
        +datetime occurred_at
        +[payload_field_from_spec]: [type]
    }

    class [RepositoryInterfaceName] {
        <<interface>>
        +find_by_id(id: UUID) [AggregateRootName]
        +save(entity: [AggregateRootName]) None
    }

    [AggregateRootName] "1" *-- "many" [EntityName] : contains
    [AggregateRootName] --> [ValueObjectName] : uses
    [AggregateRootName] ..> [EventNameFromSpec] : publishes
    [RepositoryInterfaceName] ..> [AggregateRootName] : manages
```

---

## Relationship Key

| Symbol | Meaning |
|---|---|
| `*--` | Composition (child owned, lifecycle-bound to parent) |
| `o--` | Aggregation (referenced, independent lifecycle) |
| `-->` | Association (uses) |
| `..>` | Dependency (publishes / manages) |
| `<\|--` | Inheritance |
| `<\|..` | Interface implementation |

---

## Notes

- **Aggregate invariants:** [domain rules from service spec §2 that the aggregate root enforces]
- **PII fields:** [list any fields tagged as PII in service spec §4 — these require encryption at rest]
- **Integration events:** [list any DomainEvents that cross service boundaries per system spec §5]
- **Pending sequence diagrams:** [use case names from service spec §2 that each need a `/spec-sequence-diagram`]
- **Pending state diagrams:** [entity names that have a status attribute and need a `/spec-state-diagram`]
