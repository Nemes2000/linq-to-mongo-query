---
paths:
  - "src/**/api/v*/schemas/**/*.py"
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Application/Validators/**/*.cs"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
  - "src/**/*.Api/Models/**/*.cs"
---
# Input Validation

- Validate all input at service boundary before business logic. Validate body, path params, query params, and headers separately.
- Return all validation errors in one response (422 with error.details per invalid field). Never stop at first failure.
- Unsupported Content-Type → 415. Never trust upstream — validate internally sourced inputs too.
- Whitelist allowed fields; reject/strip unknown fields.
- Strings: min/max length, no null bytes/control chars. Numbers: min/max range, integer vs float. Dates: ISO 8601 only. Emails: RFC 5321. UUIDs: validate format before DB query. Enums: reject unknown values. Files: validate MIME (content sniffing), size limit, no path traversal in filename.
- Validation logic lives in schema/request models, not in route handlers or business logic.
