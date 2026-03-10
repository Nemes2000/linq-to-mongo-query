---
name: spec
description: Controller skill for all specification tasks. Use when the user wants to generate the full specification suite for a system or service. Runs every spec-* skill in canonical order, pausing for user approval between each step.
---

# Specification Controller

Run the full specification suite in canonical order. After each spec-* skill completes and writes its file, **pause and ask the user for approval before proceeding to the next step**.

## Canonical Execution Order

Run each step below using the Skill tool. After each step completes:
1. Summarise what was written (file path + key decisions captured).
2. Ask the user: "Ready to proceed to the next step: **[next skill name]**?"
3. Wait for explicit approval before invoking the next skill.

```
Step 1: spec-system        ← system map, service inventory, event topology, cross-cutting concerns
Step 2: spec-adr           ← one ADR per significant decision surfaced in spec-system (repeat as needed)
Step 3: spec-service       ← one per service (repeat for each service identified)
Step 3b: diagrams          ← class + sequence + state diagrams for each service (run after spec-service)
Step 4: spec-api           ← one per service with a REST API
Step 5: spec-event         ← one per domain event the service publishes
Step 6: spec-resilience    ← caching, retry, circuit breakers, bulkheads, rate limiting, timeouts
Step 7: spec-cicd          ← CI pipeline stages, tooling, quality gates, artifact strategy
Step 8: spec-deployment    ← deployment strategy, promotion gates, rollback, feature flags
```

## Rules

- Always start at Step 1 (`spec-system`) unless the user explicitly says system design is not needed.
- `spec-adr` may be invoked multiple times — once per significant decision. Ask the user how many ADRs are needed after `spec-system` completes.
- `diagrams` (Step 3b) runs after each `spec-service` completes. It generates class, sequence, and state diagrams — the design artifacts that implementation must conform to.
- `spec-service`, `spec-api`, `spec-event`, `spec-resilience`, `spec-cicd`, and `spec-deployment` repeat per service. Confirm scope with the user at each step.
- Never skip the approval pause between steps. The user must confirm before each transition.
- If the user skips a step, note it and move to the next applicable skill.
