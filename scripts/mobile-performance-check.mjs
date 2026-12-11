/* global window, document, performance, PerformanceObserver, requestAnimationFrame */
import { chromium, expect } from '@playwright/test';
import { writeFile, mkdir } from 'node:fs/promises';
import process from 'node:process';
const browser=await chromium.launch({channel:'chrome'});
const results=[];
try {
 for (const width of [320,390,768]) for(let run=0;run<3;run++) {
  const context=await browser.newContext({viewport:{width,height:844},isMobile:true,hasTouch:true});
  const page=await context.newPage();const cdp=await context.newCDPSession(page);
  await cdp.send('Emulation.setCPUThrottlingRate',{rate:4});
  await page.addInitScript(()=>{window.__longTasks=[];new PerformanceObserver(list=>{window.__longTasks.push(...list.getEntries().map(e=>({start:e.startTime,duration:e.duration})));}).observe({type:'longtask',buffered:true});});
  await page.goto('http://localhost:4173/');
  await expect(page.locator('.skill-groups')).toBeAttached();
  await page.evaluate(async()=>{await document.fonts.ready;await Promise.all([...document.images].filter(i=>i.loading!=='lazy').map(i=>i.decode().catch(()=>{})));});
  const measured=await page.evaluate(async()=>{
   const frames=[];let previous;const start=performance.now();
   await new Promise(resolve=>{let i=0;function step(now){if(previous!==undefined)frames.push(now-previous);previous=now;window.scrollBy({top:36,behavior:'instant'});if(++i<180)requestAnimationFrame(step);else resolve();}requestAnimationFrame(step);});
   const sorted=[...frames].sort((a,b)=>a-b);
   return {over50ms:frames.filter(t=>t>50).length,p95:Math.round(sorted[Math.floor(sorted.length*.95)]),max:Math.round(Math.max(...frames)),scrollLongTasks:window.__longTasks.filter(t=>t.start>=start).map(t=>Math.round(t.duration)),startupLongTasks:window.__longTasks.filter(t=>t.start<start).length};
  });
  results.push({width,run,...measured});await context.close();
 }
 await mkdir('artifacts/mobile',{recursive:true});await writeFile(`artifacts/mobile/perf-${process.argv[2]||'latest'}.json`,JSON.stringify(results,null,2));
}finally{await browser.close();}
