const { fmtSize, fmtDate, filterImages, sortImages, clampZoom, lbNavIndex } = require('../lib/utils.js');

describe('fmtSize', () => {
  test('bytes under 1KB', () => {
    expect(fmtSize(0)).toBe('0 B');
    expect(fmtSize(512)).toBe('512 B');
    expect(fmtSize(1023)).toBe('1023 B');
  });

  test('kilobytes', () => {
    expect(fmtSize(1024)).toBe('1.0 KB');
    expect(fmtSize(2048)).toBe('2.0 KB');
    expect(fmtSize(1536)).toBe('1.5 KB');
  });

  test('megabytes', () => {
    expect(fmtSize(1024 * 1024)).toBe('1.00 MB');
    expect(fmtSize(2.5 * 1024 * 1024)).toBe('2.50 MB');
  });
});

describe('fmtDate', () => {
  test('returns a non-empty string for valid date', () => {
    const result = fmtDate('2024-01-15T12:00:00Z');
    expect(typeof result).toBe('string');
    expect(result.length).toBeGreaterThan(0);
  });

  test('includes the year', () => {
    const result = fmtDate('2024-06-01T00:00:00Z');
    expect(result).toContain('2024');
  });
});

describe('filterImages', () => {
  const images = [
    { name: 'photo.jpg', size: 100, mtime: '2024-01-01' },
    { name: 'vacation.png', size: 200, mtime: '2024-02-01' },
    { name: 'PHOTO_backup.jpg', size: 150, mtime: '2024-03-01' },
  ];

  test('empty filter returns all images', () => {
    expect(filterImages(images, '').length).toBe(3);
  });

  test('filters case-insensitively', () => {
    const result = filterImages(images, 'photo');
    expect(result.length).toBe(2);
    expect(result.map(i => i.name)).toContain('photo.jpg');
    expect(result.map(i => i.name)).toContain('PHOTO_backup.jpg');
  });

  test('returns empty array when no match', () => {
    expect(filterImages(images, 'xyz').length).toBe(0);
  });

  test('does not mutate original array', () => {
    filterImages(images, 'photo');
    expect(images.length).toBe(3);
  });
});

describe('sortImages', () => {
  const images = [
    { name: 'b.jpg', size: 300, mtime: '2024-03-01' },
    { name: 'a.jpg', size: 100, mtime: '2024-01-01' },
    { name: 'c.jpg', size: 200, mtime: '2024-02-01' },
  ];

  test('name-asc sorts alphabetically ascending', () => {
    const sorted = sortImages(images, 'name-asc');
    expect(sorted.map(i => i.name)).toEqual(['a.jpg', 'b.jpg', 'c.jpg']);
  });

  test('name-desc sorts alphabetically descending', () => {
    const sorted = sortImages(images, 'name-desc');
    expect(sorted.map(i => i.name)).toEqual(['c.jpg', 'b.jpg', 'a.jpg']);
  });

  test('size-desc sorts by size descending', () => {
    const sorted = sortImages(images, 'size-desc');
    expect(sorted.map(i => i.size)).toEqual([300, 200, 100]);
  });

  test('size-asc sorts by size ascending', () => {
    const sorted = sortImages(images, 'size-asc');
    expect(sorted.map(i => i.size)).toEqual([100, 200, 300]);
  });

  test('date-desc sorts newest first', () => {
    const sorted = sortImages(images, 'date-desc');
    expect(sorted[0].mtime).toBe('2024-03-01');
    expect(sorted[2].mtime).toBe('2024-01-01');
  });

  test('date-asc sorts oldest first', () => {
    const sorted = sortImages(images, 'date-asc');
    expect(sorted[0].mtime).toBe('2024-01-01');
    expect(sorted[2].mtime).toBe('2024-03-01');
  });

  test('does not mutate original array', () => {
    sortImages(images, 'name-asc');
    expect(images[0].name).toBe('b.jpg');
  });
});

describe('clampZoom', () => {
  test('zooms in', () => {
    expect(clampZoom(1, 1.25)).toBeCloseTo(1.25);
  });

  test('zooms out', () => {
    expect(clampZoom(1, 0.8)).toBeCloseTo(0.8);
  });

  test('clamps at minimum 0.1', () => {
    expect(clampZoom(0.1, 0.5)).toBeCloseTo(0.1);
  });

  test('clamps at maximum 10', () => {
    expect(clampZoom(10, 2)).toBeCloseTo(10);
  });

  test('stays within range for repeated zoom-in', () => {
    let zoom = 1;
    for (let i = 0; i < 100; i++) zoom = clampZoom(zoom, 1.1);
    expect(zoom).toBeLessThanOrEqual(10);
  });
});

describe('lbNavIndex', () => {
  test('navigates forward', () => {
    expect(lbNavIndex(0, 1, 5)).toBe(1);
    expect(lbNavIndex(4, 1, 5)).toBe(0); // wrap around
  });

  test('navigates backward', () => {
    expect(lbNavIndex(2, -1, 5)).toBe(1);
    expect(lbNavIndex(0, -1, 5)).toBe(4); // wrap around
  });

  test('handles single-image collection', () => {
    expect(lbNavIndex(0, 1, 1)).toBe(0);
    expect(lbNavIndex(0, -1, 1)).toBe(0);
  });
});
