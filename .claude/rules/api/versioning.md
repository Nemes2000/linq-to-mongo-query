---
paths:
  - "src/**/api/v*/**/*.py"
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
---
# API Versioning

- URL path prefix (/v1/, /v2/) is default; API-Version: 2 header is alternative. Every route needs a version prefix.
- Non-breaking changes (add optional field/endpoint) → same version. Breaking changes → new version. Both run simultaneously ≥90 days during transition.
- Deprecated endpoints respond with Deprecation: true, Sunset: <RFC 7231 date>, Link: <url>; rel="deprecation". Notify consumers before adding headers.
- After sunset: return 410 Gone (not 404).

Breaking changes: remove/rename field, change type/format/HTTP method/URL/success code/error semantics, add required field. Adding optional field/endpoint is non-breaking.
