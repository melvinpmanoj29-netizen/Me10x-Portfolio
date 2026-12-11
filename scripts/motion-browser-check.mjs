/* global window, Element */
import { chromium, expect } from '@playwright/test';
const browser = await chromium.launch({channel:'chrome'});
try {
 for (const reducedMotion of ['no-preference','reduce']) {
  const page=await browser.newPage({reducedMotion});
  await page.addInitScript(() => {
   window.__revealCount=0;
   const animate=Element.prototype.animate;
   Element.prototype.animate=function(frames,options) {
    if(Array.isArray(frames) && frames[0]?.opacity===0.25) window.__revealCount++;
    return animate.call(this,frames,options);
   };
  });
  await page.goto('http://localhost:5173/');
  await expect(page.locator('.hero')).toBeVisible();
  const skills=page.locator('.skill-groups');
  await skills.scrollIntoViewIfNeeded();
  await expect(skills).toBeVisible();
  await page.locator('#contact').scrollIntoViewIfNeeded();
  await expect(page.getByLabel('Name',{exact:true})).toBeVisible();
  const count=await page.evaluate(()=>window.__revealCount);
  if(reducedMotion==='reduce') expect(count).toBe(0);
  else expect(count).toBeGreaterThan(0);
  await page.getByRole('navigation',{name:'Primary'}).getByRole('link',{name:'Projects',exact:true}).click();
  await expect(page.getByRole('heading',{name:'Projects',exact:true})).toBeVisible();
  await expect(page.locator('.project-card').first()).toBeVisible();
  await page.getByLabel('Search projects').fill('no-matching-project');
  await expect(page.getByText('No projects found.')).toBeVisible();
  await page.getByLabel('Search projects').fill('');
  await expect(page.locator('.project-card').first()).toBeVisible();
  await page.close();
 }
} finally { await browser.close(); }
