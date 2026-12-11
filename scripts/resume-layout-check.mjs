/* global window, document */
import { chromium, expect } from '@playwright/test';
const browser = await chromium.launch({channel:'chrome'});
try {
 const page = await browser.newPage({viewport:{width:1440,height:1100}});
 await page.goto('http://localhost:5173/resume');
 const article=page.getByRole('article',{name:'Generated résumé'});
 await expect(article).toBeVisible();
 await page.addStyleTag({content:'.nav { visibility:hidden !important; }'});
 await article.screenshot({path:'artifacts/resume/template-desktop.png'});
 await page.setViewportSize({width:390,height:844});
 await expect(article).toBeVisible();
 if(await page.evaluate(()=>document.documentElement.scrollWidth>window.innerWidth)) throw new Error('Mobile overflow');
 await article.screenshot({path:'artifacts/resume/template-mobile.png'});
} finally { await browser.close(); }
