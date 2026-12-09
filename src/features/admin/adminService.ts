const base = import.meta.env.VITE_API_BASE_URL ?? '';
export interface Skill { id: string; name: string; description: string | null; isLearning: boolean; status: string; displayOrder: number }
export interface Media { id: string; name: string; mimeType: string; altText: string | null; status: string }
export interface PortraitSettings { mediaId: string | null; alt: string | null; visible: boolean; positionX: number; positionY: number; layout: 'editorial' | 'framed' }
export interface AdminProject { id: string; title: string; status: string; seoTitle: string | null; seoDescription: string | null }
export interface GalleryItem { mediaId: string; name: string; status: string; displayOrder: number }
async function request(path: string, init?: RequestInit) { const response = await fetch(`${base}${path}`, { ...init, credentials: 'same-origin' }); if (!response.ok) throw new Error('Request failed'); return response; }
async function token() { const response = await request('/api/auth/csrf'); const value = await response.json() as { token: string }; return value.token; }
export async function session() { try { const response = await request('/api/auth/session'); const body: unknown = await response.json(); return typeof body === 'object' && body !== null && 'authenticated' in body && body.authenticated === true; } catch { return false; } }
export async function login(email: string, password: string, code: string) { await request('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ email, password, code }) }); }
export async function skills() { return (await request('/api/admin/skills')).json() as Promise<Skill[]>; }
export async function createSkill(name: string) { await request('/api/admin/skills', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ name, description: null, isLearning: false, status: 'draft', displayOrder: 0 }) }); }
export async function updateSkill(item: Skill) { await request(`/api/admin/skills/${encodeURIComponent(item.id)}`, { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ name: item.name, description: item.description, isLearning: item.isLearning, status: item.status, displayOrder: item.displayOrder }) }); }
export async function upload(file: File, altText: string) { const data = new FormData(); data.set('file', file); data.set('altText', altText); await request('/api/admin/media', { method: 'POST', headers: { 'X-CSRF-TOKEN': await token() }, body: data }); }
export async function mediaItems() { return (await request('/api/admin/media')).json() as Promise<Media[]>; }
export async function updateMediaStatus(id: string, status: string) { await request(`/api/admin/media/${encodeURIComponent(id)}/status`, { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ status }) }); }
export async function portraitSettings() { return (await request('/api/admin/profile/portrait')).json() as Promise<PortraitSettings>; }
export async function savePortrait(settings: PortraitSettings) { await request('/api/admin/profile/portrait', { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify(settings) }); }
export async function resumeSettings() { return (await request('/api/admin/profile/resume')).json() as Promise<{ mediaId: string | null }>; }
export async function saveResume(mediaId: string | null) { await request('/api/admin/profile/resume', { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ mediaId }) }); }
export async function adminProjects() { return (await request('/api/admin/projects')).json() as Promise<AdminProject[]>; }
export async function saveProjectSeo(projectId: string, title: string, description: string) { await request(`/api/admin/projects/${encodeURIComponent(projectId)}/seo`, { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ title, description }) }); }
export async function gallery(projectId: string) { return (await request(`/api/admin/projects/${encodeURIComponent(projectId)}/media`)).json() as Promise<GalleryItem[]>; }
export async function saveGalleryItem(projectId: string, mediaId: string, displayOrder: number) { await request(`/api/admin/projects/${encodeURIComponent(projectId)}/media/${encodeURIComponent(mediaId)}`, { method: 'PUT', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ displayOrder }) }); }
export async function removeGalleryItem(projectId: string, mediaId: string) { await request(`/api/admin/projects/${encodeURIComponent(projectId)}/media/${encodeURIComponent(mediaId)}`, { method: 'DELETE', headers: { 'X-CSRF-TOKEN': await token() } }); }
export async function logout() { await request('/api/auth/logout', { method: 'POST', headers: { 'X-CSRF-TOKEN': await token() } }); }
