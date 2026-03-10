---
name: test-security
description: Security testing rules for this project. Use when setting up SAST, DAST, dependency vulnerability scanning, or reviewing security test configurations. Stack: Python bandit+safety / .NET Semgrep+dotnet-security-scan, OWASP ZAP.
---

# Security Testing Rules
> Claude acts as: Security Engineer / QA

## Security Tests

- SAST on every PR in CI. Python: `bandit` + `safety`; .NET: `dotnet-security-scan` / Semgrep.
- DAST against staging on every release candidate. Tool: OWASP ZAP or equivalent.
- Dependency vulnerability scan in CI — block pipeline on HIGH or CRITICAL findings.
- Never commit test credentials — use environment variables or secrets manager even in test config.
- SAST findings must be resolved or explicitly risk-accepted before merge. No silencing rules without documented justification.
- DAST scope limited to the staging environment — never point scanners at production.
- Security test results published as CI artifacts and retained for audit purposes.

## Run and Iterate

After writing tests, run them and iterate until green:
- Run the suite. On failure: diagnose, fix production code first (fix the test only if the test expectation or setup is wrong), re-run immediately.
- Never skip or xfail to silence failures. Fix the root cause.
- Stop and ask the user only if a fix requires a requirements decision, environment is unavailable, or the same failure persists after 3 distinct fix attempts.
