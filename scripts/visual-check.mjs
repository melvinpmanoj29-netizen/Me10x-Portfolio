/* global document, innerWidth, console */
import { chromium, devices } from '@playwright/test';
import { mkdir } from 'node:fs/promises';
const output = 'artifacts/visual';
await mkdir(output, { recursive: true });
const browser = await chromium.launch({ channel: 'chrome', headless: true });
async function capture(name, path, mobile = false) {
  const context = await browser.newContext(mobile ? { ...devices['Pixel 7'] } : { viewport: { width: 1440, height: 900 }, deviceScaleFactor: 1 });
  const page = await context.newPage();
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto(`http://localhost:5173${path}`, { waitUntil: 'networkidle', timeout: 60000 });
  await page.screenshot({ path: `${output}/${name}.png`, fullPage: true, animations: 'disabled' });
  const headings = await page.locator('h1,h2').allTextContents();
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth > innerWidth);
  console.log(`${name}: headings=${JSON.stringify(headings)}; overflow=${overflow}; errors=${JSON.stringify(errors)}`);
  if (errors.length || overflow) throw new Error(`${name}: browser errors or horizontal overflow`);
  if (name === 'homepage' || name === 'mobile-homepage') {
    for (const text of ['About me','Technical skills','Featured projects','Experience','Education','Achievements & certifications','Freelance services','Start a conversation']) if (!headings.includes(text)) throw new Error(`Missing homepage section: ${text}`);
    const portrait = page.locator('.hero__portrait');
    if (!await portrait.count() || !await portrait.evaluate(image => image.naturalWidth > 0)) throw new Error('Database portrait did not load');
    if (!await page.getByText('ME10XLUXE', { exact: true }).count()) throw new Error('Published project missing');
  }
  if (name === 'projects') {
    await page.getByLabel('Search projects').fill('Lost2Found');
    if (!await page.getByRole('link', { name: 'Lost2Found' }).count() || await page.getByRole('link', { name: 'ME10XLUXE' }).count()) throw new Error('Project search failed');
  }
  if (name === 'achievements' && !await page.getByText('Responsive Web Design').count()) throw new Error('Published achievement missing');
  if (name === 'resume' && await page.getByRole('link', { name: 'Download résumé' }).count()) throw new Error('Unexpected résumé download');
  await context.close();
}
try { await capture('homepage','/'); await capture('projects','/projects'); await capture('project-detail','/projects/me10xluxe'); await capture('achievements','/achievements'); await capture('resume','/resume'); await capture('admin-login','/admin/login'); await capture('mobile-homepage','/',true); }
finally { await browser.close(); }
