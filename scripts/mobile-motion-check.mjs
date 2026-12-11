/* global window, document, Element, requestAnimationFrame, performance */
import { chromium, expect } from '@playwright/test';
import { mkdir, writeFile } from 'node:fs/promises';
const browser=await chromium.launch({channel:'chrome'});
const results=[];
await mkdir('artifacts/mobile',{recursive:true});
try {
 for(const width of [320,390,768]) {
  const context=await browser.newContext({viewport:{width,height:844},isMobile:true,hasTouch:true,deviceScaleFactor:1});
  const page=await context.newPage();
  const errors=[];page.on('pageerror',e=>errors.push(e.message));
  await page.addInitScript(()=>{window.__reveals=0;window.__movingReveals=0;const original=Element.prototype.animate;Element.prototype.animate=function(frames,options){if(Array.isArray(frames)&&frames[0]?.opacity===0.25){window.__reveals++;if(frames[0].translate)window.__movingReveals++;}return original.call(this,frames,options);};});
  await page.goto('http://localhost:5173/');
  await expect(page.locator('.hero')).toBeVisible();
  await page.screenshot({animations:'disabled',path:`artifacts/mobile/hero-${width}.png`});
  async function overflow(){expect(await page.evaluate(()=>document.documentElement.scrollWidth-window.innerWidth)).toBeLessThanOrEqual(1);}
  await overflow();
  if(width<700){
   const menu=page.getByRole('button',{name:'Menu',exact:true});await menu.tap();
   await expect(menu).toHaveAttribute('aria-expanded','true');
   expect((await menu.boundingBox()).height).toBeGreaterThanOrEqual(43.99);
   for(const link of await page.locator('#main-menu a').all()) expect((await link.boundingBox()).height).toBeGreaterThanOrEqual(43.99);
   await page.screenshot({animations:'disabled',path:`artifacts/mobile/menu-${width}.png`});
   await page.getByRole('navigation',{name:'Primary'}).getByRole('link',{name:'Projects',exact:true}).tap();
   await expect(menu).toHaveAttribute('aria-expanded','false');
  }else await page.goto('http://localhost:5173/projects');
  await expect(page.locator('.project-card').first()).toBeVisible();await overflow();
  await page.getByLabel('Search projects').fill('no-match-mobile');await expect(page.getByText('No projects found.')).toBeVisible();
  await page.getByLabel('Search projects').fill('');await expect(page.locator('.project-card').first()).toBeVisible();
  await page.screenshot({animations:'disabled',path:`artifacts/mobile/projects-${width}.png`});
  await page.goto('http://localhost:5173/');await expect(page.locator('.skill-groups')).toBeAttached();
  const session=await context.newCDPSession(page);await session.send('Emulation.setCPUThrottlingRate',{rate:4});
  const timing=await page.evaluate(async()=>{
   const times=[];let last=performance.now();
   await new Promise(resolve=>{let i=0;function step(now){times.push(now-last);last=now;window.scrollBy({top:36,behavior:'instant'});if(++i<120)requestAnimationFrame(step);else resolve();}requestAnimationFrame(step);});
   return {frames:times.length,over50ms:times.filter(t=>t>50).length,maxMs:Math.round(Math.max(...times))};
  });
  await session.send('Emulation.setCPUThrottlingRate',{rate:1});
  await page.locator('#contact').scrollIntoViewIfNeeded();await expect(page.getByLabel('Name',{exact:true})).toBeVisible();await overflow();
  await page.screenshot({animations:'disabled',path:`artifacts/mobile/contact-${width}.png`});
  const reveals=await page.evaluate(()=>window.__reveals);expect(reveals).toBeGreaterThan(0);expect(await page.evaluate(()=>window.__movingReveals)).toBe(0);
  await page.emulateMedia({reducedMotion:'reduce'});await page.reload();await expect(page.locator('.hero')).toBeVisible();
  await page.locator('#contact').scrollIntoViewIfNeeded();expect(await page.evaluate(()=>window.__reveals)).toBe(0);
  await page.goto('http://localhost:5173/resume');await expect(page.getByRole('article')).toBeVisible();await overflow();
  await expect(page.getByRole('button',{name:'Download PDF'})).toBeEnabled();
  expect(errors).toEqual([]);results.push({width,errors,scrollAt4xCpu:timing,reveals});await context.close();
 }
 await writeFile('artifacts/mobile/results.json',JSON.stringify(results,null,2));
}finally{await browser.close();}

