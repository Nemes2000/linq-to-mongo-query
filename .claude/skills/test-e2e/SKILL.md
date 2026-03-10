---
name: test-e2e
description: End-to-end testing rules for this project. Use when writing or reviewing E2E tests with Playwright covering critical user journeys against a deployed staging environment. Stack: Python playwright / .NET Microsoft.Playwright.
---

# E2E Testing Rules
> Claude acts as: QA / Developer

## E2E Tests

- Cover critical user journeys only — not every permutation. Fewer, stable, high-value tests.
- **Stack:** Playwright (Python: `playwright`; .NET: `Microsoft.Playwright`).
- Run against a fully deployed environment (staging). Never mock in E2E tests.
- Never run E2E tests against production.
- Page Object Model (POM) pattern required — no raw selectors scattered across test files.
- Prefer `data-testid` attributes for element selection. Never select by CSS class or position.
- E2E tests are the top of the pyramid — keep them slow-to-change, high-signal, and few in number.

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
