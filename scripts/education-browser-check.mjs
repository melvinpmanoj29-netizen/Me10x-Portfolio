import { URL } from 'node:url';
import console from 'node:console';
import { chromium, expect } from '@playwright/test';
import { basename } from 'node:path';

const browser = await chromium.launch({channel:'chrome'});
try {
  for (const width of [1280,768,375]) {
    const page = await browser.newPage({viewport:{width,height:960},reducedMotion:'reduce'});
    const errors=[];
    page.on('pageerror',e=>errors.push(e.message));
    const record={id:'test',qualification:'Test degree',institution:'Fixture college',description:'Test record',status:'published',displayOrder:1,
      cgpa:null,cgpaScale:10,cgpaSemester:null,showCgpa:false,showCgpaUpdatedDate:false};
    await page.route('**/*',route=>{
      const path=new URL(route.request().url()).pathname;
      if(path==='/'||path==='/admin')return route.fulfill({path:'dist/index.html'});
      if(path.startsWith('/assets/'))return route.fulfill({path:'dist/assets/'+basename(path)});
      if(path==='/api/auth/session')return route.fulfill({json:{authenticated:true}});
      if(path==='/api/auth/csrf')return route.fulfill({json:{token:'fixture'}});
      if(path==='/api/admin/education')return route.fulfill({json:[record]});
      if(path==='/api/admin/education/test'){
        Object.assign(record,route.request().postDataJSON());
        return route.fulfill({status:204});
      }
      if(path==='/api/content/sections')return route.fulfill({json:[{section_key:'education',title:'Education'}]});
      if(path==='/api/content/education')return route.fulfill({json:[{
        id:record.id,qualification:record.qualification,institution:record.institution,description:record.description,
        ...(record.showCgpa?{cgpa:record.cgpa,cgpa_scale:record.cgpaScale,cgpa_semester:record.cgpaSemester,
          cgpa_updated_at:record.showCgpaUpdatedDate?'2026-01-03T00:00:00Z':null}:{})
      }]});
      return route.fulfill({json:[]});
    });
    await page.goto('http://localhost/admin');
    await page.locator('.cms-nav-item').filter({hasText:'Experience'}).click();
    const form=page.locator('form').filter({hasText:'Save changes'}).first();
    const score=form.getByLabel('Current CGPA');
    const save=form.getByText('Save changes');
    for(const invalid of ['-1','11','1.234']){
      await score.fill(invalid);
      await expect(save).toBeDisabled();
    }
    await score.fill('3.27');
    await form.getByLabel('Grading scale').fill('4');
    await form.getByLabel('Calculated up to semester').fill('2');
    await form.getByLabel('Display CGPA publicly').check();
    await form.getByLabel('Show last updated date').check();
    await expect(form.locator('.academic-score')).toContainText('3.27');
    await form.locator('fieldset').screenshot({path:'artifacts/grade-admin-'+width+'.png'});
    await save.click();
    await expect(form.getByText('Saved.')).toBeVisible();
    await page.goto('http://localhost/');
    const grade=page.locator('#education .academic-performance');
    await expect(grade).toContainText('3.27');
    await expect(grade).toContainText('semester 2');
    await expect(grade).toContainText('3 Jan 2026');
    expect(await page.evaluate(()=>globalThis.document.documentElement.scrollWidth<=globalThis.innerWidth)).toBe(true);
    await page.locator('#education').screenshot({path:'artifacts/grade-'+width+'.png'});
    record.cgpa=0;
    await page.reload();
    await expect(grade).toContainText('0.00');
    record.showCgpa=false;
    await page.reload();
    await expect(page.getByText('Test degree')).toBeVisible();
    await expect(grade).toHaveCount(0);
    expect(errors).toEqual([]);
    console.log('Education checks passed at',width);
    await page.close();
  }
} finally { await browser.close(); }
