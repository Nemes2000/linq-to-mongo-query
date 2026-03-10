---
name: testing
description: Controller skill for all testing tasks. Use when the user wants to write, review, or configure any kind of tests. Automatically loads all six test-* skills in parallel — unit, integration, contract, e2e, performance, and security.
---

# Testing Controller

Immediately spawn all six test-* skills as parallel subagents using the Agent tool. Do not ask the user which test types to load — always run all of them.

## Execution

Invoke all of the following in a **single message as parallel Agent tool calls**:

| Subagent skill | Covers |
|---|---|
| `test-unit` | pytest / xUnit, mocking, AAA structure, coverage ≥ 80%, naming conventions |
| `test-integration` | Testcontainers, DB isolation, full request/response including middleware and auth |
| `test-contract` | Pact CDC — consumer defines, provider verifies, Pact Broker |
| `test-e2e` | Playwright, Page Object Model, `data-testid` selectors, staging only |
| `test-perf` | locust / k6, pass/fail criteria, baseline, regression gate |
| `test-security` | bandit / Semgrep / OWASP ZAP, SAST/DAST, dependency scanning |

Wait for all six agents to complete, then proceed with the full testing rule set loaded into context.

## Rules

- Always run all six — never selectively load a subset.
- All six run in parallel to minimise latency.
- After loading, apply whichever rules are relevant to the user's specific request.

## Run and Iterate

After tests are written, drive an execution loop until all tests pass:

1. Run the full test suite for the scope in work.
2. If all pass: report results and stop.
3. If failures: read error output, identify root cause, fix code or test, re-run immediately.
4. Repeat until green. Do not batch fixes — re-run after each change.
5. Fix priority: fix production code first (logic bug); fix the test only if the test expectation or setup is wrong. Never skip or xfail to silence a failure.
6. Stop and ask the user only if: a fix requires a requirements decision, an external environment is unavailable, or the same failure repeats after 3 distinct fix attempts.
