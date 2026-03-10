---
paths:
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
  - "src/**/*.Api/Program.cs"
---
# OpenAPI Specification

- Every endpoint annotated. Spec auto-generated from code (never hand-written). Published at /openapi.json and /docs.
- Each endpoint declares: operationId (camelCase, globally unique), tags (domain), request body schema, response schema for every status code (400/401/403/404/409/422/429/500), one-sentence description.
- Use $ref for shared components — no inline duplication. Mark enums with all values, nullable fields as nullable, deprecated endpoints with deprecated: true.
- Spec versioned alongside API; breaking spec changes follow API versioning rules.
