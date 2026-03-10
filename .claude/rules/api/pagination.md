---
paths:
  - "src/**/api/v*/routers/**/*.py"
  - "src/**/*.Api/Controllers/**/*.cs"
  - "src/**/*.Api/**/*Controller.cs"
---
# Pagination

- All collection endpoints paginated. Max page size: 100 (clamp server-side). Default: 20.
- Cursor-based (default): cursor=<opaque base64 token> query param. Response meta.pagination: pageSize, nextCursor (omit when no more), hasMore. Cursors single-use, expire 24h. Never expose IDs/offsets in cursor.
- Offset-based (admin/jump-to-page only): page=<1-based>, pageSize. Response meta.pagination: total, page, pageSize, totalPages.
- Default sort must be deterministic (e.g., createdAt DESC, id ASC). Expose sort via sort=<field>&order=asc|desc. Document sortable fields in OpenAPI.
