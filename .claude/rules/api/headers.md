---
paths:
  - "src/**/api/middleware/**/*.py"
  - "src/**/core/**/*.py"
  - "main.py"
  - "src/**/*.Api/Middleware/**/*.cs"
  - "src/**/*.Api/Program.cs"
---
# Response Headers

All headers set in middleware, not in individual route handlers.

Every response: Content-Type: application/json; charset=utf-8 · X-Request-ID: <UUID> (echo client or generate) · X-Correlation-ID: <trace ID> (propagate or generate)

Rate limiting (all public endpoints): X-RateLimit-Limit · X-RateLimit-Remaining · X-RateLimit-Reset: <unix ts> · Retry-After: <seconds> (on 429)

Caching: Cache-Control: no-store (auth, mutations, user-specific) · Cache-Control: max-age=N (public stable GETs) · ETag / Last-Modified (cacheable GETs with conditional request support)

Security (global): Strict-Transport-Security: max-age=31536000; includeSubDomains · X-Content-Type-Options: nosniff · X-Frame-Options: DENY · Referrer-Policy: strict-origin-when-cross-origin · Permissions-Policy: <restrict unused features> · Content-Security-Policy: default-src 'self'; frame-ancestors 'none'; upgrade-insecure-requests (relax per-service as needed)

Deprecated endpoints: Deprecation: true · Sunset: <RFC 7231 date> · Link: <url>; rel="deprecation"
