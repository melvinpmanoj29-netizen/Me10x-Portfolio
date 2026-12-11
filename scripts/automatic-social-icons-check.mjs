import { chromium, expect } from '@playwright/test';
import { URL } from 'node:url';
import { mkdir } from 'node:fs/promises';
const browser=await chromium.launch({channel:'chrome'});
await mkdir('artifacts/icons',{recursive:true});
try{
 for(const width of [1440,390]){
  const page=await browser.newPage({viewport:{width,height:1000},reducedMotion:'reduce'});
  await page.route('**/api/content/social',async route=>{
   const response=await route.fetch();const links=await response.json();
   await route.fulfill({json:[...links,
    {id:'test-auto',platform:'NewBrand',label:'Automatic icon test',url:'https://example.com/new',show_footer:true},
    {id:'test-fallback',platform:'UnknownBrand',label:'Fallback test',url:'https://example.com/unknown',show_footer:true}]});
  });
  await page.route('**/api/social/icon?**',async route=>{
   const url=new URL(route.request().url());
   if(url.searchParams.get('platform')==='NewBrand')return route.fulfill({contentType:'image/svg+xml',body:'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24"><path fill="#0077ff" d="M12 1 23 12 12 23 1 12Z"/></svg>'});
   if(url.searchParams.get('platform')==='UnknownBrand')return route.fulfill({status:404,body:''});
   return route.continue();
  });
  await page.goto('http://localhost:5173/');
  for(const selector of ['.contact-social__list','.footer__links']){
   const region=page.locator(selector);await region.scrollIntoViewIfNeeded();
   const automatic=region.getByRole('link',{name:'Automatic icon test',exact:true});
   await expect(automatic.locator('.contact-social__mask')).toHaveCSS('background-color','rgb(201, 166, 107)');
   await expect(automatic.locator('.contact-social__mask')).toHaveCSS('mask-mode','alpha');
   const fallback=region.getByRole('link',{name:'Fallback test',exact:true});
   await expect(fallback.locator('svg.contact-social__fallback')).toHaveCSS('color','rgb(201, 166, 107)');
   await expect(fallback.locator('img')).toHaveCount(0);
   // Both paths must follow the theme token, not a hardcoded brand/filter colour.
   await page.addStyleTag({content:':root { --color-accent:rgb(160,120,60); }'});
   await expect(automatic.locator('.contact-social__mask')).toHaveCSS('background-color','rgb(160, 120, 60)');
   await expect(fallback.locator('svg.contact-social__fallback')).toHaveCSS('color','rgb(160, 120, 60)');
   await page.addStyleTag({content:':root { --color-accent:#c9a66b; }'});
   await region.screenshot({path:`artifacts/icons/automatic-${width}-${selector.includes('footer')?'footer':'contact'}.png`});
  }
  const unknown=await page.request.get('http://localhost:5173/api/social/icon?theme=monochrome-v2&platform=nonexistenttestbrand12345&url=https%3A%2F%2Fexample.com');
  expect(unknown.status()).toBe(404);
  await page.close();
 }
}finally{await browser.close();}
