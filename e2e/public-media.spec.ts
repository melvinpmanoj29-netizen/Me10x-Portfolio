import { test, expect } from '@playwright/test';

test('project detail displays published gallery and metadata', async ({ page }) => {
  await page.route('**/api/content/projects', (route) => route.fulfill({ json: [{ id: 'project-1', title: 'Example project', slug: 'example', short_description: 'Example summary', overview: null, problem_statement: null, solution: null, contributions: null, architecture: null, challenges: null, lessons_learned: null, project_type: 'Test project', project_state: null, repository_url: null, live_demo_url: null, seo_title: 'Example SEO title', seo_description: 'Example SEO description', status: 'published', featured: true, display_order: 1 }] }));
  await page.route('**/api/content/project-technologies', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/content/project-features', (route) => route.fulfill({ json: [] }));
  await page.route('**/api/content/project-media', (route) => route.fulfill({ json: [{ project_id: 'project-1', media_id: 'image-1', alt_text: 'Example screenshot' }] }));
  await page.route('**/api/media/image-1', (route) => route.fulfill({ contentType: 'image/png', body: Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64') }));
  await page.goto('/projects/example');
  const image = page.getByRole('img', { name: 'Example screenshot' }); await expect(image).toBeVisible();
  await expect.poll(() => image.evaluate((element: HTMLImageElement) => element.naturalWidth)).toBeGreaterThan(0);
  await expect(page).toHaveTitle('Example SEO title');
  await expect(page.locator('meta[name="description"]')).toHaveAttribute('content', 'Example SEO description');
});

test('résumé page offers the available download', async ({ page }) => {
  await page.route('**/api/resume/availability', (route) => route.fulfill({ json: { available: true } }));
  await page.goto('/resume');
  await expect(page.getByRole('main').getByRole('link', { name: 'Download résumé', exact: true })).toHaveAttribute('href', '/api/resume/download');
});
