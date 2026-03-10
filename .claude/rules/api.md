# API Rules — Index
> Claude acts as: Architect / Backend Developer

Rules in `.claude/rules/api/` use `paths:` frontmatter — they load automatically when Claude opens matching files. No manual activation needed.

| Rule file | Loads when working with |
|---|---|
| `api/versioning.md` | Route / controller files |
| `api/naming.md` | Route / controller files |
| `api/http.md` | Route / controller files |
| `api/envelope.md` | Route / controller / schema / DTO files |
| `api/validation.md` | Route / schema / validator files |
| `api/pagination.md` | Route / controller files |
| `api/headers.md` | Middleware / app entry-point files |
| `api/cors.md` | Middleware / app entry-point files |
| `api/idempotency.md` | Route / controller / filter files |
| `api/async-ops.md` | Route / job / worker / task files |
| `api/openapi.md` | Route / controller / Program.cs files |
