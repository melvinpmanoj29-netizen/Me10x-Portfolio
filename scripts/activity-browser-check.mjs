import { URL } from 'node:url';
import console from 'node:console';
import { chromium } from '@playwright/test';
import { basename } from 'node:path';
import { strict as assert } from 'node:assert';

const browser = await chromium.launch({channel:'chrome'});
try {
  for (const width of [1280,768,375]) {
    const page = await browser.newPage({viewport:{width,height:920},hasTouch:width<800,reducedMotion:'reduce'});
    const errors=[];
    page.on('pageerror',e=>errors.push(e.message));
    await page.route('**/*',route=>{
      const url=new URL(route.request().url());
      const path=url.pathname;
      if(path==='/')return route.fulfill({path:'dist/index.html'});
      if(path.startsWith('/assets/'))return route.fulfill({path:'dist/assets/'+basename(path)});
      if(path==='/api/content/sections')return route.fulfill({json:[{section_key:'github',title:'GitHub Activity'}]});
      if(path==='/api/github/activity'){
        const start=url.searchParams.has('year')?'2023-01-01':url.searchParams.has('period')?'2024-01-02':'2024-01-01';
        const end=start.slice(0,4)+'-12-31';
        const days=Array.from({length:(Date.parse(end)-Date.parse(start))/86400000+1},(_,i)=>({
          date:new Date(Date.parse(start)+86400000*i).toISOString().slice(0,10),count:i%5,level:i%5
        }));
        return route.fulfill({json:{username:'fixture',start,end,today:'2024-12-31',joined:'2023-01-01',synced:1704067200,
          stats:{total:1460,thisYear:730,rolling:730,active:584,current:0,longest:4,missing:0},days}});
      }
      return route.fulfill({json:[]});
    });
    await page.goto('http://localhost/');
    await page.locator('.activity-grid button').first().waitFor();
    assert.equal(await page.locator('.activity-grid button').count(),366);
    assert.equal(await page.evaluate(()=>globalThis.document.documentElement.scrollWidth<=globalThis.innerWidth),true);
    const cell=page.locator('.activity-grid button').first();
    if(width<800)await cell.tap();else await cell.hover();
    assert.match(await page.locator('output').innerText(),/2024-01-01/);
    await cell.press('ArrowDown');
    assert.match(await page.locator('output').innerText(),/2024-01-02/);
    await page.locator('#github').screenshot({path:'artifacts/activity-'+width+'.png'});
    for(const value of ['2023','rolling']){
      await page.locator('#github select').selectOption(value);
      await page.locator('.activity-grid button').first().waitFor();
      assert.equal(await page.locator('.activity-grid button').count(),365);
    }
    assert.deepEqual(errors,[]);
    console.log('Calendar passed at',width);
    await page.close();
  }
} finally {await browser.close()}
