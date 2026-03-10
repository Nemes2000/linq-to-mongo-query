const express = require('express');
const path = require('path');
const fs = require('fs');
const os = require('os');

const app = express();
const PORT = 3737;

const IMAGE_EXTENSIONS = new Set(['.jpg', '.jpeg', '.png', '.gif', '.webp', '.bmp', '.svg', '.tiff', '.tif', '.avif', '.ico']);

app.use(express.static(path.join(__dirname, 'public')));

app.get('/api/browse', (req, res) => {
  let dirPath = req.query.path || os.homedir();
  dirPath = path.resolve(dirPath);

  try {
    if (!fs.existsSync(dirPath) || !fs.statSync(dirPath).isDirectory()) {
      return res.status(400).json({ error: 'Invalid directory' });
    }

    const entries = fs.readdirSync(dirPath, { withFileTypes: true });
    const result = {
      current: dirPath,
      parent: path.dirname(dirPath) !== dirPath ? path.dirname(dirPath) : null,
      folders: [],
      images: []
    };

    for (const entry of entries) {
      if (entry.name.startsWith('.')) continue;
      const fullPath = path.join(dirPath, entry.name);
      try {
        if (entry.isDirectory()) {
          result.folders.push({ name: entry.name, path: fullPath });
        } else if (entry.isFile()) {
          const ext = path.extname(entry.name).toLowerCase();
          if (IMAGE_EXTENSIONS.has(ext)) {
            const stat = fs.statSync(fullPath);
            result.images.push({
              name: entry.name,
              path: fullPath,
              size: stat.size,
              mtime: stat.mtime
            });
          }
        }
      } catch (e) { /* skip inaccessible */ }
    }

    result.folders.sort((a, b) => a.name.localeCompare(b.name));
    result.images.sort((a, b) => a.name.localeCompare(b.name));

    res.json(result);
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

app.get('/api/image', (req, res) => {
  const imgPath = req.query.path;
  if (!imgPath) return res.status(400).send('Missing path');

  const resolved = path.resolve(imgPath);
  if (!fs.existsSync(resolved)) return res.status(404).send('Not found');

  const ext = path.extname(resolved).toLowerCase();
  const mimeMap = {
    '.jpg': 'image/jpeg', '.jpeg': 'image/jpeg',
    '.png': 'image/png', '.gif': 'image/gif',
    '.webp': 'image/webp', '.bmp': 'image/bmp',
    '.svg': 'image/svg+xml', '.tiff': 'image/tiff',
    '.tif': 'image/tiff', '.avif': 'image/avif',
    '.ico': 'image/x-icon'
  };

  res.setHeader('Content-Type', mimeMap[ext] || 'application/octet-stream');
  res.setHeader('Cache-Control', 'public, max-age=3600');
  fs.createReadStream(resolved).pipe(res);
});

app.get('/api/thumbnail', (req, res) => {
  const imgPath = req.query.path;
  if (!imgPath) return res.status(400).send('Missing path');

  const resolved = path.resolve(imgPath);
  if (!fs.existsSync(resolved)) return res.status(404).send('Not found');

  const ext = path.extname(resolved).toLowerCase();
  if (ext === '.svg' || ext === '.gif') {
    res.setHeader('Cache-Control', 'public, max-age=3600');
    res.setHeader('Content-Type', ext === '.svg' ? 'image/svg+xml' : 'image/gif');
    return fs.createReadStream(resolved).pipe(res);
  }

  try {
    const sharp = require('sharp');
    sharp(resolved)
      .resize(200, 200, { fit: 'cover' })
      .jpeg({ quality: 70 })
      .toBuffer()
      .then(buf => {
        res.setHeader('Content-Type', 'image/jpeg');
        res.setHeader('Cache-Control', 'public, max-age=3600');
        res.send(buf);
      })
      .catch(() => {
        res.setHeader('Cache-Control', 'public, max-age=3600');
        fs.createReadStream(resolved).pipe(res);
      });
  } catch (e) {
    fs.createReadStream(resolved).pipe(res);
  }
});

app.get('/api/info', (req, res) => {
  const imgPath = req.query.path;
  if (!imgPath) return res.status(400).json({ error: 'Missing path' });
  const resolved = path.resolve(imgPath);

  try {
    const stat = fs.statSync(resolved);
    const info = {
      name: path.basename(resolved),
      path: resolved,
      size: stat.size,
      mtime: stat.mtime
    };

    try {
      const sharp = require('sharp');
      sharp(resolved).metadata().then(meta => {
        info.width = meta.width;
        info.height = meta.height;
        info.format = meta.format;
        info.colorspace = meta.space;
        res.json(info);
      }).catch(() => res.json(info));
    } catch (e) {
      res.json(info);
    }
  } catch (err) {
    res.status(500).json({ error: err.message });
  }
});

app.listen(PORT, () => {
  console.log(`\n  Image Viewer running at http://localhost:${PORT}\n`);
  console.log(`  Starting from: ${os.homedir()}\n`);
});
