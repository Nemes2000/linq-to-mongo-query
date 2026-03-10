---
paths:
  - "src/**/api/middleware/**/*.py"
  - "src/**/core/**/*.py"
  - "main.py"
  - "src/**/*.Api/Middleware/**/*.cs"
  - "src/**/*.Api/Program.cs"
---
# CORS

- Configured once in middleware. Allowed origins: explicit allowlist from config — never * in production.
- With credentials (Authorization/cookies): Access-Control-Allow-Credentials: true + explicit origin required (no wildcard).
- Allowed methods: only methods the service actually uses. Allowed headers: Authorization, Content-Type, X-Request-ID minimum.
- Preflight cache: Access-Control-Max-Age: 86400. Per-environment origin lists (dev/staging/prod separate).
- Never reflect request Origin unconditionally — validate against allowlist first.
