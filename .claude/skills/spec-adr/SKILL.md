---
name: spec-adr
description: Generates an Architecture Decision Record file in docs/adr/ and writes it to disk. Triggers when a significant design decision is being made or needs to be recorded — choosing a technology stack, defining service boundaries, selecting a messaging broker, adding an external dependency, making a breaking contract change, or departing from standard patterns. Also triggers when the user says "write an ADR", "record this decision", "document why we chose X", or "we need an ADR for Y".
---

# Architecture Decision Record Generator

## Execution Steps

1. **Determine the next ADR number.** Check `docs/adr/` for existing files. Use the next sequential four-digit number (e.g. if `0003-*.md` exists, use `0004`). If the directory does not exist, start at `0001`.

2. **Gather required information from the conversation.** Extract:
   - Decision title (short, noun-phrase, kebab-case for filename)
   - Context: what situation or problem forces this decision
   - The decision itself: what was chosen
   - Alternatives that were considered and rejected
   - Consequences: positive, negative, neutral trade-offs

3. **Ask for any missing information before writing.** If title, context, decision, or at least two alternatives cannot be inferred from the conversation, ask the user to provide them. Do not write a file with unfilled placeholders.

4. **Write the file** to `docs/adr/NNNN-<kebab-title>.md` substituting all real values.

5. **After writing**, confirm the file path and remind the user: status starts as `Proposed` — change to `Accepted` once the decision is confirmed. Once `Accepted`, the ADR is immutable; supersede it with a new ADR rather than editing.

---

## Output Format

Write a file at `docs/adr/NNNN-<kebab-title>.md` with this structure, substituting all values from context:

# NNNN — [Decision title as a short declarative phrase]

**Status:** Proposed

**Date:** [today's date in YYYY-MM-DD]

## Context

[What situation forces this decision? What problem are we solving? What constraints apply? Be specific — this section must stand alone without prior knowledge.]

## Decision

[A single clear statement of what was decided. Not a list of options — a direct statement: "We will use X because Y."]

## Alternatives Considered

### [Option name]
[What this option is and why it was rejected.]

### [Option name]
[What this option is and why it was rejected.]

[Add more alternatives if relevant.]

## Consequences

**Positive:**
- [Benefit]

**Negative / trade-offs:**
- [Cost or risk — be honest, do not omit negatives]

**Neutral:**
- [Side effect that is neither clearly good nor bad]

---

*Status lifecycle: `Proposed` → `Accepted` → `Deprecated`. Once Accepted, this record is immutable. To reverse or change the decision, create a new ADR that supersedes this one.*

---

## Rules

- Status must start as `Proposed`. Never write `Accepted` on a new ADR.
- The Decision section is one direct statement, not a list of options.
- Alternatives must include at least two rejected options with explicit reasons for rejection.
- Consequences must honestly include negatives. An ADR with no negative consequences is incomplete.
- ADR triggers: new service, new data store, new messaging technology, new significant external dependency, breaking contract change, departure from Clean/Hexagonal architecture pattern.
