/* global process, console */
import { chromium, expect } from '@playwright/test';
import { mkdir } from 'node:fs/promises';
import { execFileSync } from 'node:child_process';

const prefix = process.env.CMS_TEST_PREFIX;
if (!prefix || !process.env.CMS_TEST_PASSWORD) throw new Error('Run through CmsBrowserSmoke --resume.');
const browser = await chromium.launch({ channel: 'chrome' });
const context = await browser.newContext();
const base = 'http://localhost:5173';
await mkdir('artifacts/resume', { recursive: true });
try {
  const admin = await context.newPage();
  await admin.goto(base);
  await expect(admin.locator('.footer__brand')).toBeVisible();
  await admin.keyboard.press('Control+Shift+m');
  await expect(admin.getByRole('heading', { name: 'Administrator sign in' })).toBeVisible();
  await admin.getByLabel('Email', { exact: true }).fill(process.env.CMS_TEST_EMAIL);
  await admin.getByLabel('Password', { exact: true }).fill(process.env.CMS_TEST_PASSWORD);
  await admin.getByLabel('Email', { exact: true }).fill(process.env.CMS_TEST_EMAIL);
  const loginResponse = admin.waitForResponse(r => r.url().endsWith('/api/auth/login'));
  await admin.getByRole('button', { name: 'Sign in', exact: true }).click();
  expect((await loginResponse).status()).toBe(204);
  await expect(admin.getByRole('heading', { name: 'Administration', exact: true })).toBeVisible();
  await admin.getByRole('navigation', { name: 'CMS navigation' }).getByRole('button', { name: 'Skills', exact: true }).click();
  const editor = admin.locator('section.managed-editor').filter({ has: admin.getByRole('heading', { name: 'Skills', exact: true }) });
  const first = prefix + ' PublishedAlpha';
  const second = prefix + ' PublishedBeta';
  await editor.getByRole('button', { name: 'Add record' }).click();
  await editor.getByLabel('Name', { exact: true }).fill(first);
  await editor.getByLabel('Publication', { exact: true }).selectOption('draft');
  async function save() {
    await editor.getByRole('button', { name: 'Save changes' }).click();
    await expect(editor.getByRole('status')).toHaveText('Changes saved.');
  }
  await save();
  const visitor = await browser.newContext();
  const resume = await visitor.newPage();
  await resume.goto(base + '/resume');
  async function download(label) {
    const button = resume.getByRole('button', { name: 'Download PDF', exact: true });
    await expect(button).toBeEnabled();
    const pending = resume.waitForEvent('download');
    await button.click();
    const file = await pending;
    expect(file.suggestedFilename()).toMatch(/resume\.pdf$/);
    const path = `artifacts/resume/${label}.pdf`;
    await file.saveAs(path);
    return execFileSync('python', ['-c', 'import pymupdf,sys; d=pymupdf.open(sys.argv[1]); print("".join(p.get_text() for p in d))', path], { encoding: 'utf8' });
  }
  expect(await download('draft')).not.toContain('PublishedAlpha');
  async function edit(name, status) {
    await editor.getByLabel('Search skills', { exact: true }).fill(prefix);
    await editor.getByRole('button', { name: 'Edit', exact: true }).click();
    await editor.getByLabel('Name', { exact: true }).fill(name);
    await editor.getByLabel('Publication', { exact: true }).selectOption(status);
    await save();
  }
  await edit(first, 'published');
  expect(await download('published')).toContain('PublishedAlpha');
  await edit(second, 'published');
  const updated = await download('updated');
  expect(updated).toContain('PublishedBeta');
  expect(updated).not.toContain('PublishedAlpha');
  await edit(second, 'draft');
  expect(await download('unpublished')).not.toContain('PublishedBeta');
  // A failed refresh must not export the previously cached résumé.
  await resume.route('**/api/content/**', route => route.abort());
  let unexpectedDownload = false;
  resume.on('download', () => { unexpectedDownload = true; });
  await resume.getByRole('button', { name: 'Download PDF', exact: true }).click();
  await expect(resume.getByRole('alert').filter({ hasText: 'Unable to generate PDF' })).toBeVisible({ timeout: 20000 });
  expect(unexpectedDownload).toBe(false);
  console.log('PASS: actual browser PDF downloads reflect CMS publication, edits and unpublication without reloading; drafts excluded; failed refresh does not download stale content.');
  await visitor.close();
} finally {
  await browser.close();
}
