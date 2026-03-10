---
paths:
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/application/commands/**/*.py"
  - "src/**/infrastructure/messaging/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
  - "src/**/*.Application/Commands/**/*.cs"
  - "src/**/*.Infrastructure/Messaging/**/*.cs"
---
# Long-Running & Async Operations

- Operations expected >500ms: async. Return 202 Accepted immediately with { jobId, status: "pending" } and Location: /v1/jobs/{jobId}.
- Client polls Location. Push (webhook/SSE) may supplement.
- Job statuses: pending → running → completed | failed (no other values).
- completed: result in data. failed: error with code and message — never silently discard.
- Job status endpoint is read-only (GET). Records retained ≥24h after completion.
- Subject to idempotency rules — accept Idempotency-Key to prevent duplicate job creation.
