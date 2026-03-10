---
paths:
  - "src/**/api/v*/**/*.py"
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
---
# HTTP Methods & Status Codes

Methods: GET (safe+idempotent) · POST (create/action, not idempotent) · PUT (full replace, idempotent) · PATCH (partial update) · DELETE (idempotent)

Response codes by method: POST create → 201 + Location header · DELETE → 204 no body · PUT/PATCH → 200 with updated resource · async action → 202

Status codes: 200 OK · 201 Created · 202 Accepted (async) · 204 No Content · 400 Bad Request (malformed) · 401 Unauthenticated · 403 Forbidden · 404 Not Found · 409 Conflict · 410 Gone · 415 Unsupported Media Type · 422 Validation failure · 429 Rate limited · 500 Server error · 503 Unavailable

- Never return 200 with an error body. Never return 500 for client errors. 404 is for missing resources only — empty collections return 200 with data: [].
