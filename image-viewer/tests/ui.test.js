// @ts-check
const { test, expect } = require('@playwright/test');

const BASE_URL = 'http://localhost:3737';

test.describe('Image Viewer UI', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto(BASE_URL);
    // Wait for the app to finish initial load
    await page.waitForFunction(() => !document.getElementById('loading-state')?.classList.contains('hidden') === false
      || document.getElementById('gallery')?.children.length >= 0);
    await page.waitForTimeout(500);
  });

  test('app loads and shows gallery', async ({ page }) => {
    await expect(page.locator('#app')).toBeVisible();
    await expect(page.locator('#sidebar')).toBeVisible();
    await expect(page.locator('#toolbar')).toBeVisible();
    await expect(page.locator('#gallery-container')).toBeVisible();
  });

  test('sidebar toggle button is in toolbar and always visible', async ({ page }) => {
    const toggle = page.locator('#sidebar-toggle');
    await expect(toggle).toBeVisible();
    // It should be inside #toolbar, not #sidebar
    const toolbarHasToggle = await page.locator('#toolbar #sidebar-toggle').count();
    expect(toolbarHasToggle).toBe(1);
  });

  test('sidebar toggles open and closed', async ({ page }) => {
    const sidebar = page.locator('#sidebar');
    const toggle = page.locator('#sidebar-toggle');

    // Sidebar starts open
    await expect(sidebar).not.toHaveClass(/collapsed/);

    // Click to collapse
    await toggle.click();
    await expect(sidebar).toHaveClass(/collapsed/);

    // Click to reopen — toggle is still visible because it's in the toolbar
    await expect(toggle).toBeVisible();
    await toggle.click();
    await expect(sidebar).not.toHaveClass(/collapsed/);
  });

  test('clicking a folder navigates into it', async ({ page }) => {
    const folderItems = page.locator('.folder-item');
    const count = await folderItems.count();

    if (count > 0) {
      const firstFolder = folderItems.first();
      const folderPath = await firstFolder.getAttribute('title');
      await firstFolder.click();
      await page.waitForTimeout(500);
      const currentPath = await page.locator('#current-path').textContent();
      expect(currentPath).toBe(folderPath);
    } else {
      test.skip();
    }
  });

  test('clicking an image opens the lightbox', async ({ page }) => {
    const thumbCards = page.locator('.thumb-card');
    const count = await thumbCards.count();

    if (count > 0) {
      await thumbCards.first().click();
      await expect(page.locator('#lightbox')).not.toHaveClass(/hidden/);
      await expect(page.locator('#lb-image')).toBeVisible();
    } else {
      test.skip();
    }
  });

  test('lightbox close button closes it', async ({ page }) => {
    const thumbCards = page.locator('.thumb-card');
    const count = await thumbCards.count();

    if (count > 0) {
      await thumbCards.first().click();
      await expect(page.locator('#lightbox')).not.toHaveClass(/hidden/);
      await page.locator('#lb-close').click();
      await expect(page.locator('#lightbox')).toHaveClass(/hidden/);
    } else {
      test.skip();
    }
  });

  test('lightbox zoom in button increases zoom level', async ({ page }) => {
    const thumbCards = page.locator('.thumb-card');
    const count = await thumbCards.count();

    if (count > 0) {
      await thumbCards.first().click();
      await page.waitForTimeout(300);

      const initialZoom = await page.locator('#lb-zoom-level').textContent();
      await page.locator('#lb-zoom-in').click();
      const newZoom = await page.locator('#lb-zoom-level').textContent();

      expect(initialZoom).toBe('100%');
      expect(newZoom).not.toBe('100%');
      // Zoom in means larger percentage
      const initial = parseInt(initialZoom);
      const after = parseInt(newZoom);
      expect(after).toBeGreaterThan(initial);
    } else {
      test.skip();
    }
  });

  test('lightbox zoom out button decreases zoom level', async ({ page }) => {
    const thumbCards = page.locator('.thumb-card');
    const count = await thumbCards.count();

    if (count > 0) {
      await thumbCards.first().click();
      await page.waitForTimeout(300);

      const initialZoom = await page.locator('#lb-zoom-level').textContent();
      await page.locator('#lb-zoom-out').click();
      const newZoom = await page.locator('#lb-zoom-level').textContent();

      const initial = parseInt(initialZoom);
      const after = parseInt(newZoom);
      expect(after).toBeLessThan(initial);
    } else {
      test.skip();
    }
  });

  test('search filter filters images', async ({ page }) => {
    const thumbCards = page.locator('.thumb-card');
    const initialCount = await thumbCards.count();

    if (initialCount === 0) {
      test.skip();
      return;
    }

    // Type a filter that likely matches nothing
    await page.locator('#search-input').fill('zzz_unlikely_match_xyz');
    await page.waitForTimeout(300);

    const filteredCount = await thumbCards.count();
    expect(filteredCount).toBe(0);

    // Clear filter
    await page.locator('#search-input').fill('');
    await page.waitForTimeout(300);

    const restoredCount = await thumbCards.count();
    expect(restoredCount).toBe(initialCount);
  });

  test('light theme — background is light colored', async ({ page }) => {
    const bg = await page.evaluate(() => {
      return getComputedStyle(document.body).backgroundColor;
    });
    // Should be a light color (not dark). RGB values should be high.
    // #f0f0f5 => rgb(240, 240, 245)
    expect(bg).toMatch(/rgb\(24[0-9]/);
  });
});
