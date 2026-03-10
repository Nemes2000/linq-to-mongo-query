// State
const state = {
  currentPath: null,
  images: [],
  filteredImages: [],
  viewMode: 'grid',   // 'grid' | 'list'
  thumbSize: 160,
  sort: 'name-asc',
  filter: '',
  lightbox: {
    open: false,
    index: 0,
    zoom: 1,
    rotation: 0,
    panX: 0,
    panY: 0,
    dragging: false,
    dragStartX: 0,
    dragStartY: 0,
    dragPanX: 0,
    dragPanY: 0,
  },
  slideshow: {
    active: false,
    timer: null,
    delay: 3000
  }
};

// Elements
const $ = id => document.getElementById(id);
const gallery = $('gallery');
const folderList = $('folder-list');
const currentPathEl = $('current-path');
const imageCount = $('image-count');
const emptyState = $('empty-state');
const loadingState = $('loading-state');
const lightbox = $('lightbox');
const lbImage = $('lb-image');
const lbSpinner = $('lb-spinner');
const lbFilename = $('lb-filename');
const lbCounter = $('lb-counter');
const lbDimensions = $('lb-dimensions');
const lbFilesize = $('lb-filesize');
const lbZoomLevel = $('lb-zoom-level');
const searchInput = $('search-input');

// Format helpers
function fmtSize(bytes) {
  if (bytes < 1024) return bytes + ' B';
  if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(1) + ' KB';
  return (bytes / 1024 / 1024).toFixed(2) + ' MB';
}
function fmtDate(d) {
  return new Date(d).toLocaleDateString(undefined, { year: 'numeric', month: 'short', day: 'numeric' });
}

// Browse a directory
async function browse(dirPath) {
  showLoading(true);
  try {
    const res = await fetch(`/api/browse?path=${encodeURIComponent(dirPath || '')}`);
    if (!res.ok) throw new Error(await res.text());
    const data = await res.json();

    state.currentPath = data.current;
    state.images = data.images;

    currentPathEl.textContent = data.current;
    currentPathEl.title = data.current;
    $('btn-up').disabled = !data.parent;
    $('btn-up').onclick = () => data.parent && browse(data.parent);

    renderFolders(data.folders);
    applyFilterAndSort();
  } catch (e) {
    console.error(e);
  } finally {
    showLoading(false);
  }
}

function renderFolders(folders) {
  folderList.innerHTML = '';
  if (!folders.length) {
    folderList.innerHTML = '<div style="padding:10px 12px;color:var(--text-muted);font-size:12px;">No subfolders</div>';
    return;
  }
  folders.forEach(f => {
    const div = document.createElement('div');
    div.className = 'folder-item';
    div.innerHTML = `<span class="folder-icon">📁</span><span>${f.name}</span>`;
    div.title = f.path;
    div.addEventListener('click', () => browse(f.path));
    folderList.appendChild(div);
  });
}

function applyFilterAndSort() {
  const filter = state.filter.toLowerCase();
  let imgs = state.images.filter(img =>
    !filter || img.name.toLowerCase().includes(filter)
  );

  switch (state.sort) {
    case 'name-asc':   imgs.sort((a, b) => a.name.localeCompare(b.name)); break;
    case 'name-desc':  imgs.sort((a, b) => b.name.localeCompare(a.name)); break;
    case 'date-desc':  imgs.sort((a, b) => new Date(b.mtime) - new Date(a.mtime)); break;
    case 'date-asc':   imgs.sort((a, b) => new Date(a.mtime) - new Date(b.mtime)); break;
    case 'size-desc':  imgs.sort((a, b) => b.size - a.size); break;
    case 'size-asc':   imgs.sort((a, b) => a.size - b.size); break;
  }

  state.filteredImages = imgs;
  imageCount.textContent = `${imgs.length} image${imgs.length !== 1 ? 's' : ''}`;
  renderGallery();
}

// Intersection observer for lazy loading
let observer;
function initObserver() {
  if (observer) observer.disconnect();
  observer = new IntersectionObserver(entries => {
    entries.forEach(e => {
      if (e.isIntersecting) {
        const img = e.target.querySelector('img');
        if (img && img.dataset.src) {
          img.src = img.dataset.src;
          img.dataset.src = '';
          observer.unobserve(e.target);
        }
      }
    });
  }, { rootMargin: '200px' });
}

function renderGallery() {
  gallery.innerHTML = '';
  gallery.className = state.viewMode === 'list' ? 'list-view' : '';
  gallery.style.setProperty('--thumb-size', state.thumbSize + 'px');
  emptyState.classList.toggle('hidden', state.filteredImages.length > 0);

  initObserver();

  state.filteredImages.forEach((img, idx) => {
    const card = document.createElement('div');
    card.className = 'thumb-card';
    card.dataset.index = idx;

    const thumbUrl = `/api/thumbnail?path=${encodeURIComponent(img.path)}`;

    if (state.viewMode === 'list') {
      card.innerHTML = `
        <div class="thumb-img-wrap">
          <img data-src="${thumbUrl}" alt="${img.name}" class="loading">
        </div>
        <span class="thumb-label">${img.name}</span>
        <span class="thumb-meta">${fmtSize(img.size)}</span>
        <span class="thumb-meta">${fmtDate(img.mtime)}</span>
      `;
    } else {
      card.innerHTML = `
        <div class="thumb-img-wrap">
          <img data-src="${thumbUrl}" alt="${img.name}" class="loading">
        </div>
        <div class="thumb-label">${img.name}</div>
        <span class="thumb-meta">${fmtSize(img.size)}</span>
      `;
    }

    const imgEl = card.querySelector('img');
    imgEl.onload = () => imgEl.classList.replace('loading', 'loaded');
    imgEl.onerror = () => {
      imgEl.classList.replace('loading', 'loaded');
      imgEl.style.opacity = '0.3';
    };

    card.addEventListener('click', (e) => {
      if (!e.ctrlKey) openLightbox(idx);
    });
    card.addEventListener('contextmenu', (e) => showContextMenu(e, img, idx));

    gallery.appendChild(card);
    observer.observe(card);
  });
}

// Lightbox
function openLightbox(idx) {
  state.lightbox.open = true;
  state.lightbox.index = idx;
  state.lightbox.zoom = 1;
  state.lightbox.rotation = 0;
  state.lightbox.panX = 0;
  state.lightbox.panY = 0;
  lightbox.classList.remove('hidden');
  loadLightboxImage();
  document.body.style.overflow = 'hidden';
}

function closeLightbox() {
  state.lightbox.open = false;
  lightbox.classList.add('hidden');
  lbImage.src = '';
  document.body.style.overflow = '';
  stopSlideshow();
}

function loadLightboxImage() {
  const { index } = state.lightbox;
  const img = state.filteredImages[index];
  if (!img) return;

  lbImage.style.opacity = '0';
  lbSpinner.classList.remove('hidden');

  lbImage.onload = () => {
    lbImage.style.opacity = '1';
    lbSpinner.classList.add('hidden');
    updateLightboxTransform();
    fetchAndShowInfo(img);
  };
  lbImage.onerror = () => lbSpinner.classList.add('hidden');
  lbImage.src = `/api/image?path=${encodeURIComponent(img.path)}`;

  lbFilename.textContent = img.name;
  lbCounter.textContent = `${index + 1} / ${state.filteredImages.length}`;
  lbFilesize.textContent = fmtSize(img.size);
  lbDimensions.textContent = '';
}

async function fetchAndShowInfo(img) {
  try {
    const res = await fetch(`/api/info?path=${encodeURIComponent(img.path)}`);
    const data = await res.json();
    if (data.width && data.height) {
      lbDimensions.textContent = `${data.width} × ${data.height}`;
    }
  } catch(e) {}
}

function lbNavigate(dir) {
  const len = state.filteredImages.length;
  state.lightbox.index = (state.lightbox.index + dir + len) % len;
  state.lightbox.zoom = 1;
  state.lightbox.rotation = 0;
  state.lightbox.panX = 0;
  state.lightbox.panY = 0;
  loadLightboxImage();
}

function updateLightboxTransform() {
  const { zoom, rotation, panX, panY } = state.lightbox;
  lbImage.style.transform = `translate(${panX}px, ${panY}px) rotate(${rotation}deg) scale(${zoom})`;
  lbZoomLevel.textContent = Math.round(zoom * 100) + '%';
}

function lbZoom(factor) {
  state.lightbox.zoom = Math.max(0.1, Math.min(10, state.lightbox.zoom * factor));
  updateLightboxTransform();
}

function lbSetZoom(z) {
  state.lightbox.zoom = z;
  updateLightboxTransform();
}

function lbRotate(deg) {
  state.lightbox.rotation = (state.lightbox.rotation + deg) % 360;
  updateLightboxTransform();
}

// Pan support
lbImage.addEventListener('mousedown', e => {
  if (state.lightbox.zoom <= 1) return;
  state.lightbox.dragging = true;
  state.lightbox.dragStartX = e.clientX;
  state.lightbox.dragStartY = e.clientY;
  state.lightbox.dragPanX = state.lightbox.panX;
  state.lightbox.dragPanY = state.lightbox.panY;
  e.preventDefault();
});
document.addEventListener('mousemove', e => {
  if (!state.lightbox.dragging) return;
  state.lightbox.panX = state.lightbox.dragPanX + (e.clientX - state.lightbox.dragStartX);
  state.lightbox.panY = state.lightbox.dragPanY + (e.clientY - state.lightbox.dragStartY);
  updateLightboxTransform();
});
document.addEventListener('mouseup', () => state.lightbox.dragging = false);

// Wheel zoom in lightbox
lightbox.addEventListener('wheel', e => {
  if (!state.lightbox.open) return;
  e.preventDefault();
  lbZoom(e.deltaY < 0 ? 1.1 : 0.9);
}, { passive: false });

// Slideshow
function startSlideshow(delay) {
  state.slideshow.active = true;
  state.slideshow.delay = delay;
  state.slideshow.timer = setInterval(() => lbNavigate(1), delay);
  showSlideshowBar();
}

function stopSlideshow() {
  state.slideshow.active = false;
  clearInterval(state.slideshow.timer);
  hideSlideshowBar();
}

function showSlideshowBar() {
  let bar = $('slideshow-bar');
  if (!bar) {
    bar = document.createElement('div');
    bar.id = 'slideshow-bar';
    bar.innerHTML = `
      <span>Slideshow</span>
      <button id="ss-prev" title="Previous">⏮</button>
      <button id="ss-pause" title="Pause">⏸</button>
      <button id="ss-next" title="Next">⏭</button>
      <select id="ss-speed">
        <option value="1000">1s</option>
        <option value="2000">2s</option>
        <option value="3000" selected>3s</option>
        <option value="5000">5s</option>
        <option value="8000">8s</option>
      </select>
      <button id="ss-stop" title="Stop">✕</button>
    `;
    document.body.appendChild(bar);
    $('ss-stop').onclick = stopSlideshow;
    $('ss-prev').onclick = () => lbNavigate(-1);
    $('ss-next').onclick = () => lbNavigate(1);
    $('ss-pause').onclick = () => {
      if (state.slideshow.timer) {
        clearInterval(state.slideshow.timer);
        state.slideshow.timer = null;
        $('ss-pause').textContent = '▶';
      } else {
        state.slideshow.timer = setInterval(() => lbNavigate(1), state.slideshow.delay);
        $('ss-pause').textContent = '⏸';
      }
    };
    $('ss-speed').onchange = e => {
      const d = parseInt(e.target.value);
      state.slideshow.delay = d;
      if (state.slideshow.timer) {
        clearInterval(state.slideshow.timer);
        state.slideshow.timer = setInterval(() => lbNavigate(1), d);
      }
    };
  }
  bar.style.display = 'flex';
}

function hideSlideshowBar() {
  const bar = $('slideshow-bar');
  if (bar) bar.style.display = 'none';
}

// Context menu
let ctxMenu = null;
function showContextMenu(e, img, idx) {
  e.preventDefault();
  removeContextMenu();

  const menu = document.createElement('div');
  menu.id = 'ctx-menu';
  menu.style.left = e.clientX + 'px';
  menu.style.top = e.clientY + 'px';
  menu.innerHTML = `
    <div class="ctx-item" data-action="open">🔍 Open</div>
    <div class="ctx-item" data-action="info">ℹ️ Info</div>
    <div class="ctx-sep"></div>
    <div class="ctx-item" data-action="copy-path">📋 Copy path</div>
  `;
  menu.addEventListener('click', e2 => {
    const action = e2.target.closest('[data-action]')?.dataset.action;
    if (action === 'open') openLightbox(idx);
    if (action === 'info') showInfoPanel(img);
    if (action === 'copy-path') navigator.clipboard?.writeText(img.path);
    removeContextMenu();
  });
  document.body.appendChild(menu);
  ctxMenu = menu;

  // Adjust if off-screen
  const rect = menu.getBoundingClientRect();
  if (rect.right > window.innerWidth) menu.style.left = (window.innerWidth - rect.width - 4) + 'px';
  if (rect.bottom > window.innerHeight) menu.style.top = (window.innerHeight - rect.height - 4) + 'px';
}
function removeContextMenu() {
  if (ctxMenu) { ctxMenu.remove(); ctxMenu = null; }
}
document.addEventListener('click', () => removeContextMenu());

// Info panel
async function showInfoPanel(img) {
  const panel = $('info-panel');
  const content = $('info-content');
  panel.classList.remove('hidden');
  content.innerHTML = '<div class="spinner"></div>';

  try {
    const res = await fetch(`/api/info?path=${encodeURIComponent(img.path)}`);
    const data = await res.json();
    content.innerHTML = `
      <div class="info-row"><span class="info-key">Name</span><span class="info-val" title="${data.name}">${data.name}</span></div>
      <div class="info-row"><span class="info-key">Size</span><span class="info-val">${fmtSize(data.size)}</span></div>
      ${data.width ? `<div class="info-row"><span class="info-key">Dimensions</span><span class="info-val">${data.width} × ${data.height}</span></div>` : ''}
      ${data.format ? `<div class="info-row"><span class="info-key">Format</span><span class="info-val">${data.format.toUpperCase()}</span></div>` : ''}
      <div class="info-row"><span class="info-key">Modified</span><span class="info-val">${fmtDate(data.mtime)}</span></div>
      <div class="info-row"><span class="info-key">Path</span><span class="info-val" title="${data.path}">${data.path}</span></div>
    `;
  } catch (e) {
    content.innerHTML = '<p style="color:var(--text-muted)">Failed to load info</p>';
  }
}

function showLoading(show) {
  loadingState.classList.toggle('hidden', !show);
  gallery.style.visibility = show ? 'hidden' : 'visible';
}

// Toolbar bindings
$('btn-view-grid').onclick = () => {
  state.viewMode = 'grid';
  $('btn-view-grid').classList.add('active');
  $('btn-view-list').classList.remove('active');
  renderGallery();
};
$('btn-view-list').onclick = () => {
  state.viewMode = 'list';
  $('btn-view-list').classList.add('active');
  $('btn-view-grid').classList.remove('active');
  renderGallery();
};
$('thumb-size').oninput = e => {
  state.thumbSize = parseInt(e.target.value);
  gallery.style.setProperty('--thumb-size', state.thumbSize + 'px');
};
$('sort-select').onchange = e => { state.sort = e.target.value; applyFilterAndSort(); };

let searchDebounce;
searchInput.oninput = e => {
  clearTimeout(searchDebounce);
  searchDebounce = setTimeout(() => { state.filter = e.target.value; applyFilterAndSort(); }, 200);
};

$('btn-home').onclick = () => browse('');
$('btn-slideshow').onclick = () => {
  if (state.filteredImages.length === 0) return;
  if (!state.lightbox.open) openLightbox(0);
  startSlideshow(3000);
};

// Lightbox controls
$('lb-close').onclick = closeLightbox;
$('lb-prev').onclick = () => lbNavigate(-1);
$('lb-next').onclick = () => lbNavigate(1);
$('lightbox-backdrop').onclick = closeLightbox;
$('lb-zoom-in').onclick = () => lbZoom(1.25);
$('lb-zoom-out').onclick = () => lbZoom(0.8);
$('lb-zoom-fit').onclick = () => { lbSetZoom(1); state.lightbox.panX = 0; state.lightbox.panY = 0; updateLightboxTransform(); };
$('lb-zoom-actual').onclick = () => { lbSetZoom(1); updateLightboxTransform(); };
$('lb-rotate-left').onclick = () => lbRotate(-90);
$('lb-rotate-right').onclick = () => lbRotate(90);
$('lb-fullscreen').onclick = () => {
  if (!document.fullscreenElement) document.documentElement.requestFullscreen();
  else document.exitFullscreen();
};
$('info-close').onclick = () => $('info-panel').classList.add('hidden');
$('sidebar-toggle').onclick = () => $('sidebar').classList.toggle('collapsed');

// Keyboard shortcuts
document.addEventListener('keydown', e => {
  if (e.target === searchInput) {
    if (e.key === 'Escape') { searchInput.value = ''; state.filter = ''; applyFilterAndSort(); searchInput.blur(); }
    return;
  }

  if (state.lightbox.open) {
    switch (e.key) {
      case 'Escape': closeLightbox(); break;
      case 'ArrowLeft': case 'a': lbNavigate(-1); break;
      case 'ArrowRight': case 'd': lbNavigate(1); break;
      case '+': case '=': lbZoom(1.25); break;
      case '-': lbZoom(0.8); break;
      case '0': lbSetZoom(1); state.lightbox.panX = 0; state.lightbox.panY = 0; updateLightboxTransform(); break;
      case '1': lbSetZoom(1); updateLightboxTransform(); break;
      case '[': lbRotate(-90); break;
      case ']': lbRotate(90); break;
      case 'f': case 'F':
        if (!document.fullscreenElement) document.documentElement.requestFullscreen();
        else document.exitFullscreen();
        break;
      case 's': case 'S':
        if (!state.slideshow.active) startSlideshow(3000);
        else stopSlideshow();
        break;
    }
    return;
  }

  switch (e.key) {
    case 'g': case 'G': $('btn-view-grid').click(); break;
    case 'l': case 'L': $('btn-view-list').click(); break;
    case 's': case 'S': if (state.filteredImages.length) { openLightbox(0); startSlideshow(3000); } break;
    case '/': e.preventDefault(); searchInput.focus(); break;
  }
});

// Init
browse('');
