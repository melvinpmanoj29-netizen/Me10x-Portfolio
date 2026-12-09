import { test, expect } from '@playwright/test';

test('development portrait renders without horizontal overflow', async ({ page }) => {
  await page.route('**/api/content/**', (route) => route.fulfill({ status: 503 }));
  await page.goto('/');
  const portrait = page.getByRole('img', { name: 'Black-and-white portrait of Melvin P Manoj looking upward' });
  await expect(portrait).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Melvin P Manoj' })).toBeVisible();
  await expect.poll(() => portrait.evaluate((image: HTMLImageElement) => image.naturalWidth)).toBeGreaterThan(0);
  const horizontalOverflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
  expect(horizontalOverflow).toBe(false);
});
