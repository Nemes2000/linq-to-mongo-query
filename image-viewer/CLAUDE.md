# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

```bash
npm start           # Start server on http://localhost:3737
npm run test:unit   # Jest unit tests (no server needed)
npm run test:ui     # Playwright E2E tests (requires server running on :3737)
```

Run a single Jest test: `npx jest --testPathPattern=utils`

## Architecture

**Backend** (`server.js`): Stateless Express app on port 3737. Exposes 4 REST endpoints:
- `GET /api/browse?path=<dir>` — list folders and images
- `GET /api/image?path=<file>` — serve full-resolution image
- `GET /api/thumbnail?path=<file>` — serve 200×200 JPEG via `sharp`
- `GET /api/info?path=<file>` — return image metadata

**Frontend** (`public/`): Vanilla JS SPA with no framework. State is a plain top-level object in `app.js`. DOM is manipulated directly; thumbnails are lazy-loaded via `IntersectionObserver`.

**Shared utilities** (`lib/utils.js`): Pure functions used by both `app.js` and unit tests — formatting, filtering, sorting, zoom clamping, and lightbox navigation index.

**Tests** (`tests/`):
- `utils.test.js` — Jest unit tests for all `lib/utils.js` functions
- `ui.test.js` — Playwright E2E tests covering gallery, lightbox, sidebar, sorting/filtering

## Key Details

- Supported image formats: `.jpg .jpeg .png .gif .webp .bmp .svg .tiff .tif .avif .ico`
- Thumbnail size is fixed at 200×200 JPEG; HTTP cache TTL is 3600s
- The lightbox supports zoom (0.1×–10×), pan (drag when zoomed), rotation (90° steps), and slideshow (1–8s delay)
- Search/filter runs client-side on already-fetched image list; sort has 6 modes (name/date/size × asc/desc)
- No database; no authentication by default — bind to 127.0.0.1 for local use
