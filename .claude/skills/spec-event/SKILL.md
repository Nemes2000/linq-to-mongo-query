---
name: spec-event
description: Generates a domain event or async message contract specification markdown document in docs/events/ and writes it to disk. Triggers when defining a new domain event, integration event, or async message — "define the OrderPlaced event", "spec the event contract for X", "what does the UserCreated message contain", "write an event spec", "we need to publish Y as an event". Produces a human-readable markdown spec covering payload schema, delivery guarantees, DLQ, ordering, idempotency, and versioning.
---

# Event Contract Specification Generator

## Execution Steps

1. **Extract event details from the conversation.** Look for:
   - Event name (should be past-tense domain verb: `OrderPlaced`, `PaymentFailed`)
   - Producer service
   - Consumer service(s)
   - Payload fields (names, types, which are required)
   - Whether ordering matters and on what key

2. **Ask for missing information before writing.** If event name, producer, or payload fields cannot be inferred, ask:
   - What is the event name? (past-tense domain verb)
   - Which service produces it?
   - Which services consume it?
   - What fields does the payload contain?
   - Does order of events matter? If so, what determines the partition key?

3. **Apply all event rules** (listed below) while writing. Do not list the rules in the output — apply them.

4. **Write the file** to `docs/events/<event-name-kebab>-spec.md` with all real values substituted.

5. **After writing**, confirm the file path and show the contract checklist with items pre-ticked where the spec covers them. Remind the user to register the schema in the schema registry before implementation.

---

## Event Rules to Apply While Writing

**Naming:** Past-tense domain verbs only: `OrderPlaced`, `PaymentFailed`, `UserCreated`. Once published, the name never changes. Breaking schema changes require a new event type or version suffix (`OrderPlacedV2`).

**Payload:** No PII unless the event bus is encrypted end-to-end with restricted access. Use domain UUIDs — never internal DB PKs. Include `occurredAt` (when the domain event happened, set by producer, immutable).

**Headers (every event):** `eventId` (UUID for idempotency dedup), `eventType` (const string), `eventVersion`, `producerService`, `traceParent` (W3C trace context), `publishedAt`.

**Delivery:** At-least-once assumed. Every consumer must be idempotent — deduplicate on `eventId` with a TTL-based dedup store. Processing the same event twice must be safe.

**DLQ:** Required for every consumer. Naming: `<topic>.dlq`. DLQ message must include: original payload, failure reason, failure timestamp, retry count.

**Ordering:** Must be explicitly documented. If ordering matters, define the partition key. Never assume global ordering across partitions.

**Versioning:** Events are immutable once published. To add a required field or remove a field: create a new event type. Adding optional fields to an existing event is non-breaking only if consumers handle unknown fields gracefully.

---

## Output Format

Write a file at `docs/events/<event-name-kebab>-spec.md` with this structure, filled with real values:

# Event Contract — [EventName]

**Producer:** [service name]
**Consumers:** [list of consuming services]
**Topic:** [topic name, e.g. `orders.placed`]
**DLQ:** [topic name].dlq
**Date:** [today's date]
**Status:** Draft

---

## Overview

[One paragraph: what this event represents, what triggers it, and what consumers are expected to do with it. Be specific about the business meaning.]

---

## Payload

### Headers (every message)

| Field | Type | Description |
|---|---|---|
| eventId | UUID | Unique event ID — consumers use this for idempotency deduplication |
| eventType | string (const) | `[EventName]` |
| eventVersion | string | `1.0` |
| producerService | string | `[producer service name]` |
| traceParent | string | W3C traceparent — propagate into consumer trace spans |
| publishedAt | ISO 8601 datetime | When the message was published to the broker |

### Body

| Field | Type | Required | Description |
|---|---|---|---|
| [field] | [type] | Yes/No | [what it represents; UUID for entity references, never internal PKs] |
| occurredAt | ISO 8601 datetime | Yes | When the domain event occurred — set by producer, immutable |

[Add all payload fields with types, required status, and descriptions. Flag any PII.]

**PII status:** [List any PII fields and how they are handled, or state "No PII in this payload."]

---

## Delivery Contract

**Delivery guarantee:** At-least-once. Consumers must be idempotent.

**Idempotency:** Deduplicate on `eventId`. Store processed IDs with TTL of [recommended TTL, e.g. 7 days] in [Redis / DB dedup table].

**Consumer failure handling:**
- Failed messages routed to `[topic].dlq` after [N] retries.
- DLQ message includes: original payload, `failureReason`, `failedAt`, `retryCount`.
- DLQ must be monitored and alerting configured.

**Ordering:**
[Either: "Events are partitioned by `[field]`. Ordering is guaranteed within the same `[field]` value across partitions."
Or: "No ordering guarantee. Consumers must handle out-of-order events."]

---

## Versioning

**Current version:** 1.0

**Non-breaking changes** (safe to deploy without new event type):
- Adding an optional field (only if consumers handle unknown fields gracefully)

**Breaking changes** (require new event type `[EventName]V2`):
- Removing or renaming any field
- Changing a field type or format
- Adding a required field

[Document any planned future changes or known evolution needs.]

---

## Contract Checklist

- [ ] Event name is past-tense and domain-aligned
- [ ] Schema registered in schema registry before implementation
- [ ] No PII in payload (or event bus is encrypted end-to-end)
- [ ] All entity references are UUIDs, not internal DB PKs
- [ ] `occurredAt` field present (domain time, not publish time)
- [ ] `eventId` used for consumer-side idempotency dedup
- [ ] DLQ topic defined and monitored
- [ ] Partition key and ordering guarantee documented
- [ ] Versioning plan documented
- [ ] All consumers identified and spec shared with them
