import { test, expect } from '@playwright/test';

test('contact form submits through the real API', async ({ page }, testInfo) => {
  test.skip(process.env.RUN_LOCALDB_E2E !== '1' || testInfo.project.name !== 'chromium', 'Requires isolated LocalDB and Cloudflare test configuration');
  await page.goto('/');
  await page.getByLabel('Name', { exact: true }).fill('Browser integration test');
  await page.getByLabel('Email', { exact: true }).fill('browser-test@example.invalid');
  await page.getByLabel('Project description').fill('Browser integration test enquiry for isolated database');
  const send = page.getByRole('button', { name: 'Send enquiry' });
  await expect(send).toBeEnabled({ timeout: 30000 });
  await send.click();
  await expect(page.getByText('Your enquiry has been sent.')).toBeVisible();
});
