---
name: spec-sequence-diagram
description: Generates a Mermaid sequence diagram for a specific use case and writes it to docs/diagrams/. REQUIRES the class diagram to exist first. Triggers when tracing a request flow or designing a use case — "sequence diagram for X", "flow for use case Y", "how does Z work step by step", "trace the request for X". Reads the class diagram plus ALL available specs to produce a fully resolved diagram — exact entity names, method calls, timeout values, event payloads, and validation rules from the specs.
---

# Sequence Diagram Generator

## Execution Steps

### Step 1 — Hard dependency check: class diagram

Read `docs/diagrams/<service-name>-class.md`.

- **If not found:** STOP. Output:
  > Class diagram not found at `docs/diagrams/<service-name>-class.md`.
  > Run `/spec-class-diagram` first — sequence diagrams reference its entity and method names.
- **If found:** load all class names, method signatures, relationships, and domain event names into context. These are the exact names that must appear in the sequence diagram.

### Step 2 — Read all available specs

Read every spec file available for the service and extract the following:

**From class diagram (`docs/diagrams/<service>-class.md`):**
- All entity class names → participant labels (e.g. `Domain` participant calls `Order.place()`)
- All domain method signatures → exact call labels in the diagram
- All `<<DomainEvent>>` names → used in broker publish calls
- Repository interface method names → exact call labels on Repository participant

**From service spec (`docs/architecture/service-<name>.md`):**
- §2 Use cases → pick the target use case; confirm its entry point and steps
- §3 External Dependencies → which external services are called and their criticality
- §3 Published/Consumed events → confirm broker interactions

**From API spec (`docs/api/<name>-api.md`):**
- Target endpoint → HTTP method, path, trigger label for the Client→API arrow
- Request body fields → populate the command/query constructor call parameters
- Response schema → populate the final API→Client return arrow with exact response fields
- Validation rules → populate the `alt [validation fail]` block with specific rule names
- HTTP status codes → label each return arrow (200, 201, 422, 404, etc.)

**From event spec(s) (`docs/events/*-spec.md`):**
- Event payload body fields → populate `Broker: publish [EventName] { field: value }` call
- Delivery guarantee (at-least-once, exactly-once) → note in diagram comments
- Headers (correlation_id, etc.) → include in the broker publish call

**From resilience spec (`docs/architecture/resilience-<name>.md`):**
- §3 Timeout Budget per dependency → populate `alt [timeout after Xms]` blocks with actual values
- §4 Retry policy → note retry count in the alt block comment
- §5 Circuit breaker → add a note if circuit breaker applies to the call

### Step 3 — Identify the use case

Identify exactly which use case is being diagrammed. If not specified:
- List all use cases from service spec §2 that do not yet have a sequence diagram in `docs/diagrams/`
- Ask: "Which use case should this sequence diagram cover?"

### Step 4 — Write the diagram

Write the file to `docs/diagrams/<service-name>-sequence-<use-case-kebab>.md`. Use exact names from the class diagram and specs — no generic placeholders. All values substituted.

### Step 5 — Confirm and list next steps

After writing:
- List remaining use cases that still need sequence diagrams
- List any state transitions triggered by this flow → suggest `/spec-state-diagram` for the affected entity
- Suggest `/pre-impl` when all diagrams for the service are done

---

## Rules to Apply While Drawing

- **All entity/method names from class diagram.** Never invent names. If the class diagram says `Order.place()`, the sequence diagram shows `Domain->>Domain: place(customer_id, items)`.
- **Participants map to hexagonal layers** (fixed names — keep consistent across all diagrams for a service):
  - `Client` — external caller (browser, upstream service)
  - `API` — FastAPI router / .NET controller
  - `AppService` — application service / command handler / query handler
  - `Domain` — the aggregate root or domain service (method calls on it use class diagram names)
  - `Repository` — repository interface (calls use interface method names from class diagram)
  - `DB` — the database adapter
  - `Cache` — cache adapter (only if used in this use case)
  - `Broker` — message broker (only if an event is published/consumed in this use case)
  - `[ExternalServiceName]` — named external services (use actual service name from service spec §3)
- **Call direction respects layer rules.** Client → API → AppService → Domain. AppService → Repository → DB. Never Domain → Repository.
- **Every outbound I/O call has a timeout alt block.** Use actual timeout values from resilience spec. If resilience spec not found, use a `# TODO: add timeout value` comment.
- **Return arrows on every call.** Show what each layer returns.
- **Alt blocks for all error paths** documented in the specs: validation failure (from API spec rules), not-found, domain invariant violation, timeout, circuit open.
- **Async calls use dashed arrow** `-->>` and `activate/deactivate`.
- **Event publish includes payload.** Show `Broker: publish [EventName] { key fields }` using exact field names from event spec.

---

## Output Format

Write a file at `docs/diagrams/<service-name>-sequence-<use-case>.md`:

# Sequence Diagram — [ServiceName]: [UseCaseName]

**Status:** Draft
**Date:** [today's date]
**Service:** [service-name]
**Use case:** [use case name — matches service spec §2]
**Trigger:** [HTTP METHOD /v1/path — from API spec] / [Kafka event EventName] / [Cron]
**Class diagram:** `docs/diagrams/[service-name]-class.md`

---

## Specs Read

| Spec | File | Key data used |
|---|---|---|
| Class diagram | `docs/diagrams/[service]-class.md` | Entity names, method signatures |
| Service spec | `docs/architecture/service-[name].md` | Use case steps, external deps |
| API spec | `docs/api/[name]-api.md` | Request/response shapes, validation |
| Event spec | `docs/events/[event]-spec.md` | Event payload fields |
| Resilience spec | `docs/architecture/resilience-[name].md` | Timeout values |

---

## Happy Path

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant API
    participant AppService
    participant Domain
    participant Repository
    participant DB
    participant Broker

    Client->>API: [METHOD] [/v1/path] { [request fields from API spec] }
    API->>API: validate ([validation rules from API spec])

    API->>AppService: [CommandName]([fields from request])

    AppService->>Repository: [find_method_from_class_diagram]([id])
    activate Repository
    Repository->>DB: SELECT ...
    alt timeout after [Xms from resilience spec]
        DB-->>Repository: timeout
        Repository-->>AppService: [TimeoutError]
        AppService-->>API: [TimeoutError]
        API-->>Client: 503 Service Unavailable
    end
    DB-->>Repository: [EntityName] row
    deactivate Repository
    Repository-->>AppService: [EntityName]

    AppService->>Domain: [method_from_class_diagram]([params])
    Domain-->>AppService: [ReturnType / DomainEvent]

    AppService->>Repository: [save_method_from_class_diagram]([entity])
    Repository->>DB: INSERT / UPDATE
    DB-->>Repository: ok
    Repository-->>AppService: None

    AppService->>Broker: publish [EventNameFromEventSpec] { [payload fields from event spec] }
    Broker-->>AppService: ack

    AppService-->>API: [ResponseDTO fields from API spec]
    API-->>Client: [HTTP status from API spec] { [response fields] }
```

---

## Error / Alternative Paths

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant API

    Client->>API: [METHOD] [/v1/path] { invalid payload }
    API->>API: validate — [specific rule from API spec] fails
    API-->>Client: 422 Unprocessable Entity { "errors": ["[specific message]"] }
```

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant API
    participant AppService
    participant Repository

    Client->>API: [METHOD] [/v1/path] { id: [non-existent id] }
    API->>AppService: [CommandName]([id])
    AppService->>Repository: [find_method]([id])
    Repository-->>AppService: None
    AppService-->>API: [NotFoundError]
    API-->>Client: 404 Not Found { "error": "[message]" }
```

---

## Notes

- **Timeouts:** [list each external call with its timeout value from resilience spec]
- **Idempotency:** [idempotency key if applicable — from API spec]
- **Event delivery:** [at-least-once / exactly-once — from event spec delivery contract]
- **Caching:** [cache-aside or read-through if applicable for this use case]
