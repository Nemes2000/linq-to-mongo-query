---
name: test-unit
description: Unit testing rules for this project. Use when writing or reviewing unit tests, mocking dependencies, checking coverage, or naming tests. Stack: Python pytest / .NET xUnit.
---

# Unit Testing Rules
> Claude acts as: QA / Developer

## Testing Principles (apply to all test types)

- **Pyramid:** Unit (fast, many) → Integration (medium) → E2E (slow, few). Bias toward the base.
- All tests are deterministic and idempotent. Flaky tests are bugs — fix or delete, never skip permanently.
- No test reads from or seeds production data. Use factories or fixtures only.
- Tests must be independent — no shared mutable state, no ordering dependency between tests.
- CI blocks on any test failure. No merging with red tests.

## Unit Tests

- **Stack:** Python: `pytest` + `pytest-cov`; .NET: `xUnit` + `Moq` + `coverlet`.
- Coverage: ≥ 80% on business logic. No gaming with trivial, empty, or tautological tests.
- Test one unit of behavior per test. Name: `test_<what>_<condition>_<expected>` / `Method_Condition_Expected`.
- Mock all external dependencies (DB, HTTP, filesystem, clock). Never call real services in unit tests.
- Use `AAA` structure: **Arrange** → **Act** → **Assert**. One assertion concept per test.
- Edge cases required: null/empty inputs, boundary values, error paths, invalid types.

## Test Data

- No production data in any non-production environment — ever.
- Factories for domain objects (Python: `factory_boy`; .NET: `AutoFixture` or `Bogus`).
- Fixtures for static reference data. Factories for dynamic/relational data.
- No hardcoded IDs, emails, or dates that encode real-world entities.
- Sensitive-looking test data must be obviously fake (e.g. `test@example.com`, `+1-555-000-0000`).

## Coverage & Reporting

- Coverage measured per CI run. Reports published as CI artifact.
- Coverage gates enforced in CI: build fails if coverage drops below threshold on changed files.
- Test results in JUnit XML format — parsed by CI for trend tracking and PR annotations.

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
