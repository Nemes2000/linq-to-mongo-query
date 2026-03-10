# Image Viewer — Deployment Guide

## Overview

A local-first image viewer built with Node.js + Express. It serves a browser UI on port **3737** and exposes a small REST API to browse the host filesystem, serve images, generate thumbnails (via `sharp`), and return image metadata.

---

## Requirements

| Dependency | Version |
|------------|---------|
| Node.js    | >= 18   |
| npm        | >= 9    |

---

## Installation

```bash
git clone <repo-url> image-viewer
cd image-viewer
npm install
```

---

## Running

### Development

```bash
npm start
# → http://localhost:3737
```

### Background / persistent (systemd)

Create `/etc/systemd/system/image-viewer.service`:

```ini
[Unit]
Description=Image Viewer
After=network.target

[Service]
Type=simple
WorkingDirectory=/path/to/image-viewer
ExecStart=/usr/bin/node server.js
Restart=on-failure
RestartSec=5
User=<your-user>
Environment=NODE_ENV=production

[Install]
WantedBy=multi-user.target
```

Then enable and start:

```bash
sudo systemctl daemon-reload
sudo systemctl enable image-viewer
sudo systemctl start image-viewer
sudo systemctl status image-viewer
```

### Background (PM2)

```bash
npm install -g pm2
pm2 start server.js --name image-viewer
pm2 save
pm2 startup   # follow the printed command to persist across reboots
```

---

## Configuration

All configuration is currently hardcoded in `server.js`:

| Setting | Default | How to change |
|---------|---------|---------------|
| Port    | `3737`  | Edit `const PORT = 3737` in `server.js` |
| Start directory | User home (`os.homedir()`) | Pass `?path=` query param in browser or edit the default in `/api/browse` |
| Thumbnail size | `200×200` px | Edit `sharp().resize(200, 200, ...)` in `/api/thumbnail` |
| Thumbnail quality | `70` (JPEG) | Edit `.jpeg({ quality: 70 })` in `/api/thumbnail` |
| Image cache TTL | 1 hour | Edit `max-age=3600` headers in `/api/image` and `/api/thumbnail` |

---

## API Endpoints

| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/api/browse?path=<dir>` | List folders and images in a directory |
| `GET` | `/api/image?path=<file>` | Serve the full-resolution image |
| `GET` | `/api/thumbnail?path=<file>` | Serve a 200×200 JPEG thumbnail |
| `GET` | `/api/info?path=<file>` | Return metadata (size, dimensions, format, mtime) |

Static frontend files are served from `public/`.

---

## Supported Image Formats

`.jpg` `.jpeg` `.png` `.gif` `.webp` `.bmp` `.svg` `.tiff` `.tif` `.avif` `.ico`

SVG and GIF files are passed through without processing (no thumbnail resize).

---

## Testing

### Unit tests (Jest — no server required)

```bash
npm run test:unit
```

Tests cover: `fmtSize`, `fmtDate`, `filterImages`, `sortImages`, `clampZoom`, `lbNavIndex`.

### UI tests (Playwright — requires server on :3737)

```bash
npm start &
npx playwright install --with-deps chromium
npm run test:ui
```

---

## Security Notes

- The server has **no authentication**. It can browse any path on the host filesystem readable by the running user.
- **Do not expose port 3737 to the public internet** without adding authentication (e.g. a reverse proxy with HTTP basic auth).
- Recommended: bind to `127.0.0.1` only, or firewall the port so only localhost can reach it.

To bind to localhost only, change `server.js`:

```js
// Before
app.listen(PORT, () => { ... });

// After
app.listen(PORT, '127.0.0.1', () => { ... });
```

---

## Reverse Proxy (nginx example)

```nginx
server {
    listen 80;
    server_name viewer.local;

    auth_basic "Image Viewer";
    auth_basic_user_file /etc/nginx/.htpasswd;

    location / {
        proxy_pass http://127.0.0.1:3737;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
    }
}
```

Generate credentials:

```bash
htpasswd -c /etc/nginx/.htpasswd <username>
```

---

## Project Structure

```
image-viewer/
├── server.js          # Express server + API routes
├── package.json
├── public/
│   ├── index.html     # App shell
│   ├── style.css      # Light theme UI styles
│   └── app.js         # Frontend logic (gallery, lightbox, slideshow)
├── lib/
│   └── utils.js       # Pure utility functions (used by tests)
└── tests/
    ├── utils.test.js  # Jest unit tests
    └── ui.test.js     # Playwright end-to-end tests
```
