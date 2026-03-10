---
paths:
  - "src/**/auth/**/*.py"
  - "src/**/authentication/**/*.py"
  - "src/**/authorization/**/*.py"
  - "src/**/api/middleware/**/*.py"
  - "src/**/security/**/*.py"
  - "src/**/core/**/*.py"
  - "main.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/Middleware/**/*.cs"
  - "src/**/*.Api/Filters/**/*.cs"
  - "src/**/*.Api/Program.cs"
  - "src/**/*.Api/appsettings*.json"
  - "**/docker-compose*.yml"
  - "**/Dockerfile*"
---
# Security Rules

## Threat Modeling
- docs/threat-model.md (STRIDE) required before production. Update on significant feature/architecture changes. OWASP Top 10 reviewed on every PR touching auth, input, or persistence.

## Authentication
- OAuth2 + OIDC for user-facing auth. JWT for service tokens. No custom auth schemes.
- Access tokens: short-lived. Refresh tokens: rotated on use, revocable. JWT: validate signature + `exp`/`iss`/`aud` on every request.
- API keys: Authorization header only — never in URL, body, or logs. Passwords: bcrypt or Argon2id — never MD5/SHA-1/unsalted.
- MFA for admin/privileged accounts at service level (not only gateway). Session tokens: ≥128-bit random, invalidated on logout and password change.

## Authorization
- Least privilege. Default deny. RBAC/ABAC at service level, not only gateway.
- Auth check on every endpoint and action. Never assume upstream pre-authorized. Ownership checks: user A cannot access user B's resources.
- Privilege escalation requires explicit secondary auth. Authorization logic centralized.

## Injection Prevention
- Parameterized queries/prepared statements always — no string-concatenated SQL.
- No `eval`, `exec`, subprocess with user input. File uploads: store outside webroot, malware scan (MIME and size validation in @api/validation.md). Reject oversized payloads at middleware layer before business logic.

## Secrets Management
- No secrets/credentials/keys/connection strings in source, config files, or container images.
- Inject via env vars or secrets manager (Vault, AWS Secrets Manager, Azure Key Vault). Rotation automated before production. .env local only, in .gitignore. Secret scanning in CI — blocks push.

## Transport Security
- TLS 1.2 min externally (1.3 preferred). mTLS for all internal service-to-service. Trusted CA certs, automated renewal — no self-signed in staging/prod. HSTS configured in response headers middleware (see @api/headers.md).

## CSRF Protection
- Set SameSite=Lax or Strict on all session cookies.
- CSRF tokens required for state-mutating form submissions when the service uses cookies for auth.
- For Bearer/JWT-only APIs with no cookies: CSRF is not applicable — document this explicitly in the threat model.

## Container & Infrastructure
- Non-root user, minimal base image, read-only filesystem. No secrets in ENV or image layers. Drop unused Linux capabilities; apply seccomp/AppArmor. Network policies: default deny, explicit allow.

## Data & Privacy
- No PII/tokens/passwords/credentials in URLs, logs, errors, or event payloads. Sensitive data encrypted at rest (KMS). Backups with separate key. PII access audit-logged. See @data.md.

## Incident Response
- SECURITY.md in every repo. HIGH/CRITICAL patched within 24h; MEDIUM within 7 days. Follow docs/runbooks/security-incident.md. Post-mortem required for every incident.
