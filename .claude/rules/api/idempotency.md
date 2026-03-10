---
paths:
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
  - "src/**/*.Api/Filters/**/*.cs"
---
# Idempotency

- All POST endpoints with side effects support Idempotency-Key header (UUID v4, client-generated).
- Server stores key → (response body + status), scoped per user + endpoint. TTL: 24h.
- Replay (same key+user+endpoint): return cached response with Idempotency-Replayed: true. Replay with different body: 422.
- Check idempotency before any business logic or DB writes. Storage must be atomic (Redis SET NX or equivalent).
- GET, PUT, DELETE are inherently idempotent — no key needed. PATCH with side effects: add support.
