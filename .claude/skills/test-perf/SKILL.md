---
name: test-perf
description: Performance testing rules for this project. Use when writing load tests, defining SLA thresholds, or evaluating performance regressions. Stack: Python locust / .NET k6 or NBomber.
---

# Performance Testing Rules
> Claude acts as: QA / SRE

## Performance Tests

- Baseline performance test required per service before first production promotion.
- **Stack:** Python: `locust`; .NET: `k6` or `NBomber`.
- Define pass/fail criteria **before** running: p95 latency threshold, max error rate, min throughput.
- Run against staging with production-like data volume. Never against production.
- Performance regression (> 20% degradation vs baseline) blocks promotion.
- Document the baseline result as a reference artifact — rerun on every significant change.
- Isolate the environment during perf runs — no concurrent deployments or unrelated load.

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
