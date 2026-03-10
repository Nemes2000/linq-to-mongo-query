---
name: test-integration
description: Integration testing rules for this project. Use when writing or reviewing integration tests against real databases, HTTP services, or message brokers using Testcontainers. Stack: Python pytest+httpx+testcontainers / .NET xUnit+WebApplicationFactory+Testcontainers.
---

# Integration Testing Rules
> Claude acts as: QA / Developer

## Integration Tests

- **Stack:** Python: `pytest` + `httpx` + `testcontainers-python`; .NET: `xUnit` + `WebApplicationFactory` + `Testcontainers`.
- Containerized dependencies only (Docker via Testcontainers). Never rely on shared/external test environments.
- Cover: all DB interactions (CRUD, transactions, constraints), all external HTTP calls, message broker publish/consume.
- Use a dedicated test database — isolated per test run, migrated fresh, and torn down after via Testcontainers. Never reuse state between runs.
- HTTP integration tests: test full request/response including middleware, auth, validation, and error handling.
- Test realistic payloads — not just happy path. Include 400/401/403/404/422/500 response scenarios.

## Test Data

- No production data in any non-production environment — ever.
- Factories for domain objects (Python: `factory_boy`; .NET: `AutoFixture` or `Bogus`).
- Fixtures for static reference data. Factories for dynamic/relational data.
- No hardcoded IDs, emails, or dates that encode real-world entities.
- Sensitive-looking test data must be obviously fake (e.g. `test@example.com`, `+1-555-000-0000`).

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
