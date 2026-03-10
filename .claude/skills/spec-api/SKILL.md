---
name: spec-api
description: Generates a REST API specification markdown document in docs/api/ and writes it to disk. Triggers when the user asks to design, specify, or document the REST API for a service — "spec the API for X", "what endpoints does the order service expose", "design the REST surface", "write the API spec", or "define the endpoints for Y". Produces a human-readable markdown spec covering all endpoints with request/response shapes, status codes, validation rules, pagination, idempotency, versioning, auth, and headers.
---

# REST API Specification Generator

## Execution Steps

1. **Identify the service name and known endpoints** from the conversation. Look for: service name, resource names, operations described, domain context.

2. **Ask for missing information before writing.** If the service name or at least one endpoint cannot be inferred, ask the user:
   - What is the service name?
   - What resources does it expose?
   - What operations are needed per resource (list, get, create, update, delete, custom actions)?
   - Are any operations long-running (> 500ms) and should be async?

3. **Apply all API rules** (listed below) while writing. Do not list the rules in the output — apply them to produce correct spec content.

4. **Write the file** to `docs/api/<service-name>-api.md` with all real values substituted.

5. **After writing**, confirm the file path and suggest running `/spec-adr` if the API introduces a significant new external contract.

---

## API Rules to Apply While Writing

**Versioning:** All routes use `/v1/` URL prefix. Breaking changes (field removed/renamed, type changed, required field added, URL changed) require a new version. Non-breaking changes deploy to the same version.

**Resource naming:** Plural nouns, kebab-case. HTTP method is the verb — no verbs in paths. Nested resources max 2 levels. Non-CRUD actions as sub-resource (e.g. `POST /payments/{id}/refund`). All IDs are UUIDs.

**HTTP semantics:** `POST` create → `201 Created` + `Location` header. `DELETE` → `204 No Content`. `PUT`/`PATCH` → `200 OK` with updated resource. Async operations → `202 Accepted` + `Location: /v1/jobs/{jobId}`.

**Response envelope (every response):**
```json
{ "data": ..., "error": null, "meta": { "requestId": "uuid", "timestamp": "ISO8601" } }
{ "data": null, "error": { "code": "UPPER_SNAKE", "message": "...", "details": [...] }, "meta": {...} }
```

**Pagination:** All collection endpoints paginated. Max 100, default 20. Cursor-based by default (`cursor` param, `nextCursor`/`hasMore` in meta). Offset-based only for admin UIs.

**Validation:** All input validated at boundary. All errors returned in one `422` response. `415` for wrong Content-Type. Whitelist allowed fields.

**Idempotency:** Every `POST` that creates a resource or triggers a side effect must accept `Idempotency-Key: <UUID>` header. 24h TTL. Replay returns `Idempotency-Replayed: true`.

**Async operations:** Operations > 500ms return `202 Accepted` with `{ "jobId": "...", "status": "pending" }` immediately. Client polls `GET /v1/jobs/{jobId}`. Statuses: `pending` → `running` → `completed | failed`. Records kept ≥ 24h.

**Headers (all responses via middleware):** `Content-Type: application/json; charset=utf-8`, `X-Request-ID`, `X-Correlation-ID`, rate-limit headers on public endpoints, security headers (`Strict-Transport-Security`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`).

**CORS:** Explicit origin allowlist from config. Never `*` in production. Credentials require explicit named origin. `Access-Control-Max-Age: 86400`.

**Auth:** Bearer JWT on all endpoints. Validate `exp`, `iss`, `aud` on every request.

---

## Output Format

Write a file at `docs/api/<service-name>-api.md` with this structure, filled with real endpoint details:

# [Service Name] — REST API Specification

**Version:** v1
**Base URL:** `/v1`
**Auth:** Bearer JWT (OAuth2/OIDC). All endpoints require a valid token unless noted.
**Date:** [today's date]
**Status:** Draft

---

## Common Behaviour

### Response Envelope
Every response uses the same top-level structure:
```json
{
  "data": <object | array | null>,
  "error": <object | null>,
  "meta": { "requestId": "<uuid>", "timestamp": "<ISO 8601 UTC>" }
}
```
`data` is null on error. `error` is null on success. Never both populated.

### Error Object (on failure)
```json
{
  "code": "UPPER_SNAKE_CASE",
  "message": "Human-readable, safe to display",
  "details": [{ "field": "fieldName", "message": "what's wrong" }]
}
```
`details` only present on `422` validation errors.

### Standard Status Codes
| Code | Meaning |
|---|---|
| 200 | Success |
| 201 | Resource created |
| 202 | Accepted (async operation started) |
| 204 | Success, no body (DELETE) |
| 400 | Malformed request |
| 401 | Missing or invalid token |
| 403 | Authenticated but not authorised |
| 404 | Resource not found |
| 409 | Conflict (duplicate, wrong state) |
| 410 | Gone (deprecated endpoint after sunset) |
| 415 | Unsupported Content-Type |
| 422 | Validation failure |
| 429 | Rate limit exceeded |
| 500 | Unhandled server error |

### Pagination (collection endpoints)
Cursor-based: pass `cursor=<token>` (omit on first request), `pageSize` (max 100, default 20).
Response meta includes `pageSize`, `nextCursor` (omit when last page), `hasMore`.

---

## Endpoints

[For each resource, write a section like this:]

### [Resource Name]

#### `GET /v1/[resources]`
[One sentence: what this returns.]

**Query parameters:**
| Parameter | Type | Required | Description |
|---|---|---|---|
| cursor | string | No | Pagination cursor |
| pageSize | integer | No | 1–100, default 20 |
| [filter param] | [type] | No | [what it filters] |

**Response `200`:**
```json
{
  "data": [
    { [fields with types and descriptions] }
  ],
  "error": null,
  "meta": {
    "requestId": "uuid",
    "timestamp": "2024-01-01T00:00:00Z",
    "pagination": { "pageSize": 20, "nextCursor": "...", "hasMore": true }
  }
}
```

---

#### `GET /v1/[resources]/{id}`
[One sentence.]

**Path parameters:** `id` — UUID of the [resource].

**Response `200`:** `{ "data": { [resource fields] }, "error": null, "meta": {...} }`

**Response `404`:** Resource not found.

---

#### `POST /v1/[resources]`
[One sentence.]

**Headers:**
| Header | Required | Description |
|---|---|---|
| Idempotency-Key | Yes | UUID v4, client-generated |

**Request body (`application/json`):**
```json
{
  "[field]": "[type] — [description, constraints]",
  "[field]": "[type] — [description, constraints, required/optional]"
}
```

**Validation rules:**
- [field]: [type, min/max length or range, format, required/optional]

**Response `201`:**
```
Location: /v1/[resources]/{id}
Body: { "data": { [created resource] }, "error": null, "meta": {...} }
```

**Response `422`:** Validation failure — `error.details` lists every invalid field.

**Response `409`:** [When this conflicts — describe the condition.]

---

[Repeat for PUT/PATCH/DELETE and any custom actions. For async endpoints add:]

#### `POST /v1/[resources]/{id}/[action]` _(async)_
[One sentence.]

**Response `202`:**
```json
{
  "data": { "jobId": "uuid", "status": "pending" },
  "error": null,
  "meta": { "requestId": "uuid", "timestamp": "..." }
}
```
Poll `GET /v1/jobs/{jobId}` for result. Job records retained ≥ 24 hours.

---

## Versioning

Current version: `v1`. Served at `/v1/`.

**Breaking changes** (field removed/renamed, type changed, URL changed, required field added) require a new version (`v2`). Both versions run simultaneously for minimum 90 days during transition. Deprecated versions respond with `Deprecation: true`, `Sunset: <date>` headers.

---

## Next Steps

- Run `/spec-adr` if this API introduces a new significant external contract
- Run `/spec-event` for any async operations that publish domain events
- Implement OpenAPI annotations from this spec once implementation begins
