import { apiUrl } from '../../lib/apiUrl';

export type ContentStatus = 'draft' | 'published' | 'archived';
export interface Skill { id: string; name: string; description: string | null; isLearning: boolean; status: ContentStatus | string; displayOrder: number }
export interface Media { id: string; name: string; mimeType: string; altText: string | null; status: string }
export interface PortraitSettings { mediaId: string | null; alt: string | null; visible: boolean; positionX: number; positionY: number; layout: 'editorial' | 'framed' }
export interface ProfileSettings { fullName: string; brandName: string; headline: string | null; tagline: string | null; bio: string | null; availability: string | null; status: ContentStatus }
export interface AdminProject { id: string; title: string; status: string; seoTitle: string | null; seoDescription: string | null }
export interface ProjectPayload {
  title: string; slug: string; shortDescription: string | null; overview: string | null;
  problemStatement: string | null; solution: string | null; contributions: string | null;
  architecture: string | null; challenges: string | null; lessonsLearned: string | null;
  projectType: string | null; projectState: string | null; repositoryUrl: string | null;
  liveDemoUrl: string | null; status: ContentStatus; featured: boolean; displayOrder: number;
  features: string[]; technologies: string[];
}
export interface AdminProjectDetail extends ProjectPayload { id: string; seoTitle: string | null; seoDescription: string | null }
export interface Achievement { id: string; title: string; description: string | null; status: ContentStatus; displayOrder: number; mediaId: string | null }
export interface Experience { id: string; title: string; organisation: string; description: string | null; status: ContentStatus; displayOrder: number }
export interface PerformanceFields {
  cgpa: number | null;
  cgpaScale: number;
  cgpaSemester: number | null;
  showCgpa: boolean;
  showCgpaUpdatedDate: boolean;
}
export interface Education extends PerformanceFields { cgpaUpdatedAt?: string | null; id: string; qualification: string; institution: string; description: string | null; status: ContentStatus; displayOrder: number }
export interface GalleryItem { mediaId: string; name: string; status: string; displayOrder: number }

async function request(path: string, init?: RequestInit) {
  const response = await fetch(apiUrl(path), { ...init, credentials: 'include' });
  if (!response.ok) throw new Error('Request failed');
  return response;
}
async function token() {
  const response = await request('/api/auth/csrf');
  const value = await response.json() as { token: string };
  return value.token;
}
async function sendJson(path: string, method: 'POST' | 'PUT' | 'DELETE', body?: unknown) {
  const headers: Record<string, string> = { 'X-CSRF-TOKEN': await token() };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  return request(path, { method, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
}

export async function session() {
  try {
    const response = await request('/api/auth/session');
    const body: unknown = await response.json();
    return typeof body === 'object' && body !== null && 'authenticated' in body && body.authenticated === true;
  } catch { return false; }
}
export async function login(email: string, password: string) {
  await request('/api/auth/login', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': await token() }, body: JSON.stringify({ email, password }) });
}
export async function logout() { await sendJson('/api/auth/logout', 'POST'); }

export async function profileSettings() { return (await request('/api/admin/profile')).json() as Promise<ProfileSettings>; }
export async function saveProfile(settings: ProfileSettings) { await sendJson('/api/admin/profile', 'PUT', settings); }

export async function skills() { return (await request('/api/admin/skills')).json() as Promise<Skill[]>; }
export async function createSkill(name: string) { await sendJson('/api/admin/skills', 'POST', { name, description: null, isLearning: false, status: 'draft', displayOrder: 0 }); }
export async function updateSkill(item: Skill) { await sendJson(`/api/admin/skills/${encodeURIComponent(item.id)}`, 'PUT', { name: item.name, description: item.description, isLearning: item.isLearning, status: item.status, displayOrder: item.displayOrder }); }
export async function deleteSkill(id: string) { await sendJson(`/api/admin/skills/${encodeURIComponent(id)}`, 'DELETE'); }

export async function upload(file: File, altText: string) {
  const data = new FormData();
  data.set('file', file);
  data.set('altText', altText);
  const response = await request('/api/admin/media', { method: 'POST', headers: { 'X-CSRF-TOKEN': await token() }, body: data });
  return response.json() as Promise<{ id: string }>;
}
export async function mediaItems() { return (await request('/api/admin/media')).json() as Promise<Media[]>; }
export async function updateMediaStatus(id: string, status: string) { await sendJson(`/api/admin/media/${encodeURIComponent(id)}/status`, 'PUT', { status }); }
export async function deleteMedia(id: string) { await sendJson(`/api/admin/media/${encodeURIComponent(id)}`, 'DELETE'); }

export async function portraitSettings() { return (await request('/api/admin/profile/portrait')).json() as Promise<PortraitSettings>; }
export async function savePortrait(settings: PortraitSettings) { await sendJson('/api/admin/profile/portrait', 'PUT', settings); }

export async function adminProjects() { return (await request('/api/admin/projects')).json() as Promise<AdminProject[]>; }
export async function adminProject(id: string) { return (await request(`/api/admin/projects/${encodeURIComponent(id)}`)).json() as Promise<AdminProjectDetail>; }
export async function createProject(item: ProjectPayload) { return (await sendJson('/api/admin/projects', 'POST', item)).json() as Promise<{ id: string }>; }
export async function updateProject(id: string, item: ProjectPayload) { await sendJson(`/api/admin/projects/${encodeURIComponent(id)}`, 'PUT', item); }
export async function deleteProject(id: string) { await sendJson(`/api/admin/projects/${encodeURIComponent(id)}`, 'DELETE'); }
export async function saveProjectSeo(projectId: string, title: string, description: string) { await sendJson(`/api/admin/projects/${encodeURIComponent(projectId)}/seo`, 'PUT', { title, description }); }
export async function gallery(projectId: string) { return (await request(`/api/admin/projects/${encodeURIComponent(projectId)}/media`)).json() as Promise<GalleryItem[]>; }
export async function saveGalleryItem(projectId: string, mediaId: string, displayOrder: number) { await sendJson(`/api/admin/projects/${encodeURIComponent(projectId)}/media/${encodeURIComponent(mediaId)}`, 'PUT', { displayOrder }); }
export async function removeGalleryItem(projectId: string, mediaId: string) { await sendJson(`/api/admin/projects/${encodeURIComponent(projectId)}/media/${encodeURIComponent(mediaId)}`, 'DELETE'); }

export async function achievements() { return (await request('/api/admin/achievements')).json() as Promise<Achievement[]>; }
export async function createAchievement(item: Omit<Achievement, 'id'>) { return (await sendJson('/api/admin/achievements', 'POST', item)).json() as Promise<{ id: string }>; }
export async function updateAchievement(item: Achievement) { await sendJson(`/api/admin/achievements/${encodeURIComponent(item.id)}`, 'PUT', { title: item.title, description: item.description, status: item.status, displayOrder: item.displayOrder, mediaId: item.mediaId }); }
export async function deleteAchievement(id: string) { await sendJson(`/api/admin/achievements/${encodeURIComponent(id)}`, 'DELETE'); }

export async function experiences() { return (await request('/api/admin/experiences')).json() as Promise<Experience[]>; }
export async function createExperience(item: Omit<Experience, 'id'>) { return (await sendJson('/api/admin/experiences', 'POST', item)).json() as Promise<{ id: string }>; }
export async function updateExperience(item: Experience) { await sendJson(`/api/admin/experiences/${encodeURIComponent(item.id)}`, 'PUT', { title: item.title, organisation: item.organisation, description: item.description, status: item.status, displayOrder: item.displayOrder }); }
export async function deleteExperience(id: string) { await sendJson(`/api/admin/experiences/${encodeURIComponent(id)}`, 'DELETE'); }

export async function educationItems() { return (await request('/api/admin/education')).json() as Promise<Education[]>; }
export async function createEducation(item: Omit<Education, 'id'>) { return (await sendJson('/api/admin/education', 'POST', item)).json() as Promise<{ id: string }>; }
export async function updateEducation(item: Education) { await sendJson(`/api/admin/education/${encodeURIComponent(item.id)}`, 'PUT', { qualification: item.qualification, institution: item.institution, description: item.description, status: item.status, displayOrder: item.displayOrder, cgpa: item.cgpa, cgpaScale: item.cgpaScale, cgpaSemester: item.cgpaSemester, showCgpa: item.showCgpa, showCgpaUpdatedDate: item.showCgpaUpdatedDate }); }
export async function deleteEducation(id: string) { await sendJson(`/api/admin/education/${encodeURIComponent(id)}`, 'DELETE'); }
