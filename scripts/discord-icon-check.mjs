import { chromium, expect } from '@playwright/test';
import { mkdir } from 'node:fs/promises';
const browser=await chromium.launch({channel:'chrome'});
await mkdir('artifacts/icons',{recursive:true});
try {
 for(const width of [1440,390]) {
  const page=await browser.newPage({viewport:{width,height:1000},reducedMotion:'reduce'});
  // A Discord logo must work even if the remote icon service fails.
  await page.route('**/api/social/icon?**',route=>route.abort());
  await page.goto('http://localhost:5173/');
  const discord=page.locator('.contact-social__link').filter({hasText:'Discord'});
  await expect(discord).toHaveCount(1);
  await expect(discord.locator('svg[fill="currentColor"]')).toHaveCSS('color','rgb(201, 166, 107)');
  await expect(discord.locator('img')).toHaveCount(0);
  await discord.scrollIntoViewIfNeeded();
  await page.locator('.contact-social__list').screenshot({path:`artifacts/icons/discord-${width}.png`});
  const footer=page.locator('.footer__link').filter({hasText:'Discord'});
  if(await footer.count()) await expect(footer.locator('svg[fill="currentColor"]')).toHaveCSS('color','rgb(201, 166, 107)');
  await page.close();
 }
}finally{await browser.close();}
