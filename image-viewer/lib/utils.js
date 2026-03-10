// Pure utility functions shared between app.js and tests

function fmtSize(bytes) {
  if (bytes < 1024) return bytes + ' B';
  if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(1) + ' KB';
  return (bytes / 1024 / 1024).toFixed(2) + ' MB';
}

function fmtDate(d) {
  return new Date(d).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' });
}

function filterImages(images, filterStr) {
  const f = filterStr.toLowerCase();
  return f ? images.filter(img => img.name.toLowerCase().includes(f)) : images.slice();
}

function sortImages(images, sort) {
  const imgs = images.slice();
  switch (sort) {
    case 'name-asc':  imgs.sort((a, b) => a.name.localeCompare(b.name)); break;
    case 'name-desc': imgs.sort((a, b) => b.name.localeCompare(a.name)); break;
    case 'date-desc': imgs.sort((a, b) => new Date(b.mtime) - new Date(a.mtime)); break;
    case 'date-asc':  imgs.sort((a, b) => new Date(a.mtime) - new Date(b.mtime)); break;
    case 'size-desc': imgs.sort((a, b) => b.size - a.size); break;
    case 'size-asc':  imgs.sort((a, b) => a.size - b.size); break;
  }
  return imgs;
}

function clampZoom(zoom, factor) {
  return Math.max(0.1, Math.min(10, zoom * factor));
}

function lbNavIndex(current, dir, total) {
  return (current + dir + total) % total;
}

if (typeof module !== 'undefined') {
  module.exports = { fmtSize, fmtDate, filterImages, sortImages, clampZoom, lbNavIndex };
}
