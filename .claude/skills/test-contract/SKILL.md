---
name: test-contract
description: Contract testing rules for this project. Use when writing or verifying consumer-driven contract tests between services using Pact. Stack: Python pact-python / .NET PactNet.
---

# Contract Testing Rules
> Claude acts as: QA / Developer

## Core Rules

- Required for every service-to-service integration. **Principle: Consumer-Driven Contract Testing (CDC).**
- **Stack:** Pact (Python: `pact-python`; .NET: `PactNet`). Contracts published to a Pact Broker.
- Consumer defines the contract. Provider verifies it. Provider CI must run contract verification on every build.
- Breaking a contract fails the provider build — provider cannot deploy until contract is satisfied.

## Scope

- Contract tests verify the *shape* of interactions (request/response structure, field names, types) — not business logic or infrastructure behaviour.
- Do not use contract tests as a substitute for integration or E2E tests.
- One contract per consumer–provider pair. Scope to the interactions that consumer actually uses — not the full provider API.

## Workflow

- Consumer writes interaction expectations → generates a Pact file → publishes to Pact Broker.
- Provider pulls Pact file from Broker → replays interactions against the real provider → verifies responses match.
- Provider CI runs verification on every build. A failed verification blocks the provider deploy.
- Consumer-side mock must reflect realistic provider behaviour — it is a binding contract the real provider must satisfy, not a wishlist.

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
