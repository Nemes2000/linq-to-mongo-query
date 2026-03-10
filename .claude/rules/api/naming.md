---
paths:
  - "src/**/api/v*/**/*.py"
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
---
# API Resource Naming & URL Design

- Resources: plural nouns, lowercase, kebab-case (/payment-methods). No verbs in paths — HTTP method is the verb.
- Single resource: path param (/users/{id}). Filtering/sorting/search: query params.
- Nesting: max 2 levels (/users/{id}/orders). Beyond 2: flat resource with filter.
- Non-CRUD actions: sub-resource noun (POST /payments/{id}/refund). IDs are opaque strings (UUID), never sequential integers.
