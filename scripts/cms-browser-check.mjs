/* global process, console */

import { Buffer } from 'node:buffer';

import { chromium, expect } from '@playwright/test';

import { mkdir } from 'node:fs/promises';

const prefix=process.env.CMS_TEST_PREFIX;

if(!prefix||!process.env.CMS_TEST_PASSWORD)throw new Error('Run through the isolated account harness.');

const browser=await chromium.launch({channel:'chrome',headless:true});

const context=await browser.newContext({viewport:{width:1440,height:1000}});const page=await context.newPage();

const base='http://localhost:5173';let contactOriginal;let resumeOriginal;

async function api(path,method='GET',data){const csrf=await context.request.get(base+'/api/auth/csrf');const token=(await csrf.json()).token;const response=await context.request.fetch(base+path,{method,headers:{'X-CSRF-TOKEN':token},data});if(!response.ok())throw new Error(`${method} ${path}: ${response.status()} ${await response.text()}`);return response.status()===204?null:response.json();}

async function nav(name){console.log('Checking '+name);await page.getByRole('navigation',{name:'CMS navigation'}).getByRole('button',{name,exact:true}).click();}

async function save(){await page.getByRole('button',{name:'Save changes',exact:true}).click();await expect(page.getByRole('status').filter({hasText:'Changes saved.'})).toBeVisible();}

try{

 await page.goto(base+'/admin/login');

 await page.getByLabel('Email',{exact:true}).fill(process.env.CMS_TEST_EMAIL);await page.getByLabel('Password',{exact:true}).fill(process.env.CMS_TEST_PASSWORD);await page.getByRole('button',{name:'Sign in',exact:true}).click();await expect(page.getByRole('heading',{name:'Administration',exact:true})).toBeVisible();await page.reload();await expect(page.getByRole('heading',{name:'Administration',exact:true})).toBeVisible();

 const anonymous=await browser.newContext();expect((await anonymous.request.get(base+'/api/admin/manage/categories')).status()).toBe(401);await anonymous.close();

 await nav('Skills');const categoryPanel=page.locator('section.managed-editor').filter({has:page.getByRole('heading',{name:'Skill categories',exact:true})});await categoryPanel.getByRole('button',{name:'Add record'}).click();await categoryPanel.getByLabel('Name',{exact:true}).fill(prefix+' category');await categoryPanel.getByLabel('Publication',{exact:true}).selectOption('published');await categoryPanel.getByRole('button',{name:'Save changes'}).click();await expect(categoryPanel.getByRole('status')).toHaveText('Changes saved.');

 const skillPanel=page.locator('section.managed-editor').filter({has:page.getByRole('heading',{name:'Skills',exact:true})});await skillPanel.getByRole('button',{name:'Add record'}).click();await skillPanel.getByLabel('Name',{exact:true}).fill(prefix+' skill');await skillPanel.getByLabel('Category',{exact:true}).selectOption({label:prefix+' category'});await skillPanel.getByLabel('Publication',{exact:true}).selectOption('published');await skillPanel.getByRole('button',{name:'Save changes'}).click();await expect(skillPanel.getByRole('status')).toHaveText('Changes saved.');

 const publicPage=await context.newPage();await publicPage.goto(base);await expect(publicPage.getByRole('heading',{name:prefix+' category'})).toBeVisible();await expect(publicPage.getByText(prefix+' skill',{exact:true})).toBeVisible();

 await nav('Certificates');await page.getByRole('button',{name:'Add record'}).click();await page.getByLabel('Title',{exact:true}).fill(prefix+' certificate');await page.getByLabel('Issuing organisation').fill('Test issuer');await page.getByLabel('Detailed description').fill('Temporary browser verification record');await page.getByLabel('Date earned').fill('2026-12-10');await page.getByLabel('Verification URL').fill('https://example.com/credential');await page.getByLabel('Publication',{exact:true}).selectOption('published');

 const imageField=page.locator('.media-field').filter({hasText:'Certificate image'});await imageField.getByRole('button',{name:'Select or upload media'}).click();await page.getByRole('button',{name:'Upload new',exact:true}).click();await page.getByLabel('File',{exact:true}).setInputFiles({name:prefix+'.png',mimeType:'image/png',buffer:Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=','base64')});await page.getByLabel('Alternative text',{exact:true}).fill('Temporary certificate image');await page.getByRole('button',{name:'Upload draft',exact:true}).click();await expect(page.getByRole('button',{name:'Use selected media'})).toBeEnabled();await page.getByRole('button',{name:'Use selected media'}).click();await expect(imageField.getByRole('img')).toBeVisible();await save();

 const media=await api('/api/admin/media');const image=media.find(x=>x.name===prefix+'.png');expect(image.status).toBe('draft');expect((await context.request.get(base+`/api/media/${image.id}`)).status()).toBe(404);expect((await context.request.get(base+`/api/admin/media/${image.id}/preview`)).status()).toBe(200);

 await api(`/api/admin/media/${image.id}/status`,'PUT',{status:'published'});await publicPage.goto(base+'/achievements');await publicPage.getByRole('button',{name:prefix+' certificate',exact:true}).click();await expect(publicPage.getByRole('dialog')).toBeVisible();await expect(publicPage.getByText('Test issuer',{exact:true})).toBeVisible();await publicPage.getByRole('button',{name:'Enlarge image'}).click();await publicPage.keyboard.press('Escape');await expect(publicPage.getByRole('dialog')).not.toBeVisible();

 const csrf=(await (await context.request.get(base+'/api/auth/csrf')).json()).token;expect((await context.request.delete(base+`/api/admin/media/${image.id}`,{headers:{'X-CSRF-TOKEN':csrf}})).status()).toBe(409);


 const project=await api('/api/admin/projects','POST',{title:prefix+' project',slug:prefix,shortDescription:'Browser cover test',status:'published',featured:true,displayOrder:0,features:[],technologies:[]});
 await nav('Projects');const covers=page.locator('section.managed-editor').filter({has:page.getByRole('heading',{name:'Project cover images',exact:true})});await covers.getByLabel('Search project cover images').fill(prefix);await covers.getByRole('button',{name:'Edit',exact:true}).click();await covers.getByRole('button',{name:'Select or upload media'}).click();await page.getByLabel('Search media').fill(prefix+'.png');await page.locator('.picker-grid button').first().click();await page.getByRole('button',{name:'Use selected media'}).click();await covers.getByRole('button',{name:'Save changes'}).click();await expect(covers.getByText('Changes saved.')).toBeVisible();
 await publicPage.goto(base+'/projects/'+prefix);await expect(publicPage.locator('.project-cover')).toBeVisible();
 await nav('Services');await page.getByRole('button',{name:'Add record'}).click();await page.getByLabel('Title',{exact:true}).fill(prefix+' service');await page.getByLabel('Publication',{exact:true}).selectOption('published');await page.getByRole('button',{name:'Select or upload media'}).click();await page.getByLabel('Search media').fill(prefix+'.png');await page.locator('.picker-grid button').first().click();await page.getByRole('button',{name:'Use selected media'}).click();await save();await publicPage.goto(base);await expect(publicPage.locator('#services article').filter({hasText:prefix+' service'}).getByRole('img')).toBeVisible();
 await api(`/api/admin/media/${image.id}/status`,'PUT',{status:'draft'});await publicPage.reload();await expect(publicPage.locator('#services article').filter({hasText:prefix+' service'}).getByRole('img')).toHaveCount(0);expect((await api('/api/content/projects')).find(x=>x.id===project.id).cover_id).toBeNull();await api(`/api/admin/media/${image.id}/status`,'PUT',{status:'published'});
 const invalid=await context.request.post(base+'/api/admin/media',{headers:{'X-CSRF-TOKEN':(await (await context.request.get(base+'/api/auth/csrf')).json()).token},multipart:{file:{name:prefix+'-invalid.png',mimeType:'image/png',buffer:Buffer.from([137,80,78,71,13,10,26,10])}}});expect(invalid.status()).toBe(400);

 await nav('Projects');await covers.getByLabel('Search project cover images').fill(prefix);await covers.getByRole('button',{name:'Edit',exact:true}).click();await covers.getByRole('button',{name:'Replace media'}).click();await page.getByRole('button',{name:'Upload new',exact:true}).click();await page.getByLabel('File',{exact:true}).setInputFiles({name:prefix+'-replacement.png',mimeType:'image/png',buffer:Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=','base64')});await page.getByLabel('Alternative text',{exact:true}).fill('Replacement cover');await page.getByRole('button',{name:'Upload draft',exact:true}).click();await expect(page.getByRole('button',{name:'Use selected media'})).toBeEnabled();await page.getByRole('button',{name:'Use selected media'}).click();await covers.getByRole('button',{name:'Save changes'}).click();await expect(covers.getByText('Changes saved.')).toBeVisible();const replacement=(await api('/api/admin/media')).find(x=>x.name===prefix+'-replacement.png');expect((await api('/api/content/projects')).find(x=>x.id===project.id).cover_id).toBeNull();await api(`/api/admin/media/${replacement.id}/status`,'PUT',{status:'published'});await publicPage.goto(base+'/projects/'+prefix);await expect(publicPage.getByRole('img',{name:'Replacement cover'})).toBeVisible();
 await nav('Services');await page.getByLabel('Search freelance services').fill(prefix);await page.getByRole('button',{name:'Edit',exact:true}).click();await page.getByRole('button',{name:'Replace media'}).click();await page.getByLabel('Search media').fill(prefix+'-replacement.png');await page.locator('.picker-grid button').first().click();await page.getByRole('button',{name:'Use selected media'}).click();await save();await publicPage.goto(base);await expect(publicPage.locator('#services').getByRole('img',{name:'Replacement cover'})).toBeVisible();
 console.log('PASS: direct replacement upload, draft replacement hidden, publication and service replacement display.');
 console.log('PASS: shared-picker project cover and service imagery, public display, unpublication and truncated upload rejection.');
 await nav('Social links');await page.getByRole('button',{name:'Add record'}).click();await page.getByLabel('Platform',{exact:true}).fill('Custom');await page.getByLabel('Display label').fill(prefix+' social');await page.getByLabel('HTTPS URL').fill('https://example.com/profile');await page.getByLabel('Publication',{exact:true}).selectOption('published');await save();

 contactOriginal=(await api('/api/admin/manage/contact'))[0];await nav('Contact information');await page.getByRole('button',{name:'Edit',exact:true}).click();await page.getByLabel('Public email',{exact:true}).fill(prefix+'@example.invalid');await page.getByLabel('Show email publicly').check();await save();await publicPage.goto(base);await expect(publicPage.getByRole('link',{name:prefix+'@example.invalid',exact:true})).toBeVisible();await expect(publicPage.getByRole('link',{name:prefix+' social ↗'})).toBeVisible();

 await publicPage.getByLabel('Name',{exact:true}).fill(prefix+' enquiry');await publicPage.getByLabel('Email',{exact:true}).fill('browser@example.invalid');await publicPage.getByLabel('Project description').fill('Temporary browser enquiry for database verification.');await expect(publicPage.getByRole('button',{name:'Send enquiry'})).toBeEnabled();await publicPage.getByRole('button',{name:'Send enquiry'}).click();await expect(publicPage.getByRole('status').filter({hasText:'Your enquiry has been sent.'})).toBeVisible();

 await nav('Enquiries');await page.getByLabel('Search enquiries').fill(prefix);await page.getByRole('button',{name:'Edit',exact:true}).click();await page.getByLabel('Enquiry status').selectOption('In Progress');await page.getByLabel('Internal notes').fill('Temporary verification note');await save();expect((await api('/api/admin/manage/enquiries')).find(x=>x.name===prefix+' enquiry').status).toBe('In Progress');

 await mkdir('artifacts/cms',{recursive:true});await page.screenshot({path:'artifacts/cms/enquiries.png',fullPage:true});await publicPage.setViewportSize({width:390,height:844});await publicPage.goto(base);await publicPage.screenshot({path:'artifacts/cms/mobile-home.png',fullPage:true});



 // Exercise PDF upload/select with the real résumé editor; restore the user's reference afterwards.

 resumeOriginal=await api('/api/admin/profile/resume');

 await nav('Résumé');await page.getByRole('button',{name:/Select or upload media|Replace media/}).click();await page.getByRole('button',{name:'Upload new',exact:true}).click();

 const pdf=Buffer.from('%PDF-1.4\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Count 0/Kids[]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF');

 await page.getByLabel('File',{exact:true}).setInputFiles({name:prefix+'.pdf',mimeType:'application/pdf',buffer:pdf});await page.getByRole('button',{name:'Upload draft',exact:true}).click();await expect(page.getByRole('button',{name:'Use selected media'})).toBeEnabled();page.once('dialog',d=>d.accept());await page.getByRole('button',{name:'Use selected media'}).click();await page.getByRole('button',{name:'Save résumé',exact:true}).click();await expect(page.getByText('Résumé settings saved.')).toBeVisible();

 const pdfAsset=(await api('/api/admin/media')).find(x=>x.name===prefix+'.pdf');expect((await context.request.get(base+`/api/admin/media/${pdfAsset.id}/preview`)).headers()['content-type']).toContain('application/pdf');expect((await api('/api/resume/availability')).available).toBe(true);

 await api(`/api/admin/media/${pdfAsset.id}/status`,'PUT',{status:'draft'});expect((await context.request.get(base+'/api/resume/download')).status()).toBe(404);

 await api('/api/admin/profile/resume','PUT',resumeOriginal);resumeOriginal=null;

 const testSkill=(await api('/api/admin/manage/skills')).find(x=>x.name===prefix+' skill');const testCategory=(await api('/api/admin/manage/categories')).find(x=>x.name===prefix+' category');

 await api('/api/admin/manage/categories/'+testCategory.id,'PUT',{...testCategory,status:'draft'});expect((await api('/api/content/skills')).some(x=>x.id===testSkill.id)).toBe(false);

 await api('/api/admin/manage/categories/'+testCategory.id,'PUT',{...testCategory,status:'published'});

 await nav('Skills');await skillPanel.getByLabel('Search skills').fill(prefix);await skillPanel.getByRole('button',{name:'Edit',exact:true}).click();await skillPanel.getByLabel('Name',{exact:true}).fill(prefix+' edited skill');await skillPanel.getByRole('button',{name:'Save changes'}).click();await expect(skillPanel.getByText(prefix+' edited skill',{exact:true})).toBeVisible();await skillPanel.getByRole('button',{name:'Edit',exact:true}).click();page.once('dialog',d=>d.accept());await skillPanel.getByRole('button',{name:'Delete record'}).click();await expect(skillPanel.getByText('Record deleted.')).toBeVisible();

 await categoryPanel.getByLabel('Search skill categories').fill(prefix);await categoryPanel.getByRole('button',{name:'Edit',exact:true}).click();page.once('dialog',d=>d.accept());await categoryPanel.getByRole('button',{name:'Delete record'}).click();await expect(categoryPanel.getByText('Record deleted.')).toBeVisible();

 const noCsrf=await context.request.post(base+'/api/admin/manage/social',{data:{platform:'x',label:'x',url:'https://example.com',status:'draft'}});expect(noCsrf.status()).toBe(400);

 console.log('PASS: PDF upload, publication confirmation, résumé selection/preview/unpublish, category visibility, skill edit/delete, category delete and CSRF rejection.');

 await api('/api/admin/manage/contact/'+contactOriginal.id,'PUT',contactOriginal);contactOriginal=null;

 await page.getByRole('button',{name:'Sign out',exact:true}).click();await expect(page.getByRole('heading',{name:'Administrator sign in'})).toBeVisible();expect((await context.request.get(base+'/api/admin/manage/enquiries')).status()).toBe(401);

 console.log('PASS: browser login, reload session, category/skill creation and public update, direct upload, draft preview, certificate detail/zoom/Escape, referenced-media deletion rejection, contact/social publication, enquiry submission and management, logout and anonymous rejection.');

}finally{if(resumeOriginal)await api('/api/admin/profile/resume','PUT',resumeOriginal);if(contactOriginal)await api('/api/admin/manage/contact/'+contactOriginal.id,'PUT',contactOriginal);await browser.close();}

