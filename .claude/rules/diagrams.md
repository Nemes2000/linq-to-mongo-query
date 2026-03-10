---
paths:
  - "**/domain/**"
  - "**/Domain/**"
  - "**/application/**"
  - "**/Application/**"
---
# Diagram Conformance Rules

Diagrams in docs/diagrams/ are the source of truth. Read them before writing any domain or application code.

## Pre-Implementation Gate
- If docs/diagrams/ has files for the current service/feature, read them before writing any code. Run /pre-impl if not yet loaded.
- If diagrams are missing: no class diagram = run /spec-class-diagram; no sequence diagram = run /spec-sequence-diagram; no state diagram = run /spec-state-diagram; all missing = run /diagrams.

## Class Diagram Conformance
- Class names, attribute names, and types must match the diagram exactly. No renaming, abbreviating, or synonyms.
- Relationships: composition (child owned, deleted with parent), aggregation (referenced by ID, independent lifecycle), inheritance (class inheritance), interface (abstract base in domain, concrete in infrastructure).
- Stereotypes: AggregateRoot = entry point for aggregate, no external mutation of children. ValueObject = immutable, equality by value, no setters. DomainEvent = immutable, past-tense name, data only. Interface = abstract in domain layer.
- Method names on domain classes must match the diagram. Use domain language, not CRUD verbs.
- If implementation reveals a design error, update the diagram first, then change the code.

## Sequence Diagram Conformance
- Layer call order (API to AppService to Domain to Repository) must follow the diagram exactly.
- Every DB, cache, or external service call must appear in the diagram. Add new I/O to the diagram before writing the code.
- Return types and error alt blocks must be implemented as shown. Dashed return arrows indicate async — implement with async/await or message publishing.

## State Machine Conformance
- Every state in the diagram maps to an enum value. Every arrow maps to a domain method. No undocumented states or transitions.
- Guard conditions (annotations in brackets) must be checked in the domain method; failed guards raise a typed domain exception.
- Side effects (/ DomainEventName annotations) must publish that event on transition.
- Invalid transitions raise a typed domain exception. Terminal states reject all further transition attempts.

## Diagram Update Protocol
- If implementation reveals a gap or error: stop, update the diagram in docs/diagrams/, then resume coding. Never silently diverge from diagrams.
