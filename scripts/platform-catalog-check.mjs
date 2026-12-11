import { chromium, expect } from '@playwright/test';
import { mkdir } from 'node:fs/promises';
const browser=await chromium.launch({channel:'chrome'});
await mkdir('artifacts/icons',{recursive:true});
try {
 for(const width of [1440,390]) {
  const page=await browser.newPage({viewport:{width,height:1000},reducedMotion:'reduce'});
  let remoteRequests=0;
  await page.route('**/api/social/icon?**',route=>{remoteRequests++;return route.abort();});
  await page.route('**/api/content/social',route=>route.fulfill({json:[
   {id:'ig',platform:'My photos',label:'Instagram',url:'https://www.instagram.com/example',show_footer:true},
   {id:'yt',platform:'Videos',label:'YouTube',url:'https://youtu.be/example',show_footer:true},
   {id:'wa',platform:'Message me',label:'WhatsApp',url:'https://wa.me/123',show_footer:true}
  ]}));
  await page.goto('http://localhost:5173/');
  for(const selector of ['.contact-social__list','.footer__links']) {
   const region=page.locator(selector);await region.scrollIntoViewIfNeeded();
   for(const name of ['Instagram','YouTube','WhatsApp']) {
    const link=region.getByRole('link',{name,exact:true});
    await expect(link.locator('.contact-social__mask')).toHaveCSS('background-color','rgb(201, 166, 107)');
    await expect(link.locator('.contact-social__mask')).toHaveCSS('mask-mode','alpha');
    expect(await link.locator('.contact-social__loader').evaluate(image=>image.complete && image.naturalWidth>0)).toBe(true);
    await expect(link.locator('.contact-social__fallback')).toHaveCount(0);
   }
   await region.screenshot({path:`artifacts/icons/catalog-${width}-${selector.includes('footer')?'footer':'contact'}.png`});
  }
  expect(remoteRequests).toBe(0);
  await page.close();
 }
} finally {await browser.close();}
