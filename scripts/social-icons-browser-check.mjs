/* global getComputedStyle */
import { chromium, expect } from '@playwright/test';
import { mkdir, writeFile } from 'node:fs/promises';
const gold='rgb(201, 166, 107)';
const browser=await chromium.launch({channel:'chrome'});
const results=[];
await mkdir('artifacts/icons',{recursive:true});
try {
 for(const width of [1440,390]) {
  const page=await browser.newPage({viewport:{width,height:1000},isMobile:width<700,hasTouch:width<700,reducedMotion:'reduce'});
  await page.goto('http://localhost:5173/');
  await expect(page.getByRole('heading',{name:'Find me online'})).toBeVisible();
  await page.locator('.contact-social__list').scrollIntoViewIfNeeded();
  await page.locator('.contact-social__list img').evaluateAll(async images=>{await Promise.all(images.map(i=>i.decode().catch(()=>{})));});
  await page.locator('.contact-social__list').screenshot({path:`artifacts/icons/contact-${width}.png`});
  await page.locator('.footer').scrollIntoViewIfNeeded();
  await page.locator('.footer img').evaluateAll(async images=>{await Promise.all(images.map(i=>i.decode().catch(()=>{})));});
  await expect(page.locator('.contact-social__link svg.contact-social__fallback')).toHaveCount(2);
  await expect(page.locator('.footer__link svg.contact-social__fallback')).toHaveCount(2);
  for(const icon of await page.locator('.contact-social__link svg,.footer__link svg').all()) await expect(icon).toHaveCSS('color',gold);
  await page.locator('.footer').screenshot({path:`artifacts/icons/footer-${width}.png`});
  results.push({width,icons:await page.locator('.contact-social__link,.footer__link').evaluateAll(links=>links.map(link=>({label:link.textContent,icons:[...link.querySelectorAll('svg,img')].map(icon=>({type:icon.tagName,color:getComputedStyle(icon).color,filter:getComputedStyle(icon).filter,src:icon.getAttribute('src')}))})))});
  await page.close();
 }
 await writeFile('artifacts/icons/inspection.json',JSON.stringify(results,null,2));
}finally{await browser.close();}
