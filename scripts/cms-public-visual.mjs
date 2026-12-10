/* global console */
import { chromium, expect } from '@playwright/test';
const browser=await chromium.launch({channel:'chrome'});
try {
 for(const [name,width,height] of [['desktop',1440,1000],['mobile',390,844]]) {
  const page=await browser.newPage({viewport:{width,height}});
  await page.goto('http://localhost:5173/');
  await expect(page.getByRole('heading',{name:'Technical skills',exact:true})).toBeVisible();
  await expect(page.getByRole('heading',{name:'Programming Languages',exact:true})).toBeVisible();
  await expect(page.getByRole('heading',{name:"Let's work together.",exact:true})).toBeVisible();
  await page.locator('.hero__portrait').evaluate(image=>image.decode());
  await page.screenshot({path:`artifacts/cms/${name}-home.png`,fullPage:true,animations:'disabled'});
  const overflow=await page.evaluate(()=>globalThis.document.documentElement.scrollWidth>globalThis.innerWidth);
  expect(overflow).toBe(false);console.log(`${name}: grouped skills, contact, portrait, no overflow verified`);await page.close();
 }
} finally {await browser.close();}
