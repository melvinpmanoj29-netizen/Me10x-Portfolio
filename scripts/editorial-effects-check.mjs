/* global getComputedStyle */
import { chromium, expect } from '@playwright/test';
const browser=await chromium.launch({channel:'chrome'});
try {
 for(const mode of ['desktop','mobile','reduce']) {
  const page=await browser.newPage({viewport:{width:mode==='mobile'?390:1440,height:900},isMobile:mode==='mobile',hasTouch:mode==='mobile',reducedMotion:mode==='reduce'?'reduce':'no-preference'});
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.goto('http://localhost:5173/');
  const button=page.locator('.hero__actions .button').first();await expect(button).toBeVisible();await button.hover();
  const sheen=await button.evaluate(el=>getComputedStyle(el,'::before').animationName);
  expect(sheen).toBe(mode==='desktop'?'button-sheen':'none');
  const heading=page.locator('.public-heading').first();await heading.scrollIntoViewIfNeeded();
  await expect(heading).toHaveAttribute('data-revealed','true');
  const card=page.locator('.public-card').first();await card.scrollIntoViewIfNeeded();await card.hover();
  if(mode==='desktop') await expect.poll(()=>card.evaluate(el=>getComputedStyle(el,'::after').opacity)).toBe('0.7');
  else expect(await card.evaluate(el=>getComputedStyle(el,'::after').content)).toBe('none');
  await page.goto('http://localhost:5173/projects');await expect(page.getByRole('heading',{name:'Projects',exact:true})).toBeVisible();
  await page.getByLabel('Search projects').fill('no-match-effect-check');await expect(page.getByText('No projects found.')).toBeVisible();
  expect(errors).toEqual([]);await page.close();
 }
} finally {await browser.close();}
