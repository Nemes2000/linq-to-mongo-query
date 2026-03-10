---
paths:
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/api/v*/schemas/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
  - "src/**/*.Api/Models/**/*.cs"
---
# Response Envelope

Every response: { data: <obj|array|null>, error: <obj|null>, meta: { requestId: <string>, timestamp: <ISO8601 UTC> } }

- data is null on error; error is null on success. Never both populated.
- meta.requestId echoes X-Request-ID. Always present.

Error object: { code: <UPPER_SNAKE_CASE>, message: <user-safe string>, details: [{field, message}] }
- details only for 422 (one entry per invalid field). Never expose stack traces, SQL, or file paths.

Collections: data: [...] + meta.pagination: {...}. Empty collections → 200 with data: [].
