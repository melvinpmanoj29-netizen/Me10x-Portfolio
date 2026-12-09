import type { Project } from '../../lib/database.types';
export interface ProjectRelations { technologies: Record<string, string[]>; media: Record<string, { url: string; alt: string }[]>; features: Record<string, string[]> }
export async function getProjectRelations(): Promise<ProjectRelations> {
  const [links, features, images] = await Promise.all([read<{ project_id: string; name: string }[]>('project-technologies'), read<{ project_id: string; content: string }[]>('project-features'), read<{ project_id: string; media_id: string; alt_text: string | null }[]>('project-media')]);
  const result: ProjectRelations = { technologies: {}, media: {}, features: {} };
  for (const row of features) (result.features[row.project_id] ??= []).push(row.content);
  for (const row of links) (result.technologies[row.project_id] ??= []).push(row.name);
  for (const row of images) (result.media[row.project_id] ??= []).push({ url: `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/media/${encodeURIComponent(row.media_id)}`, alt: row.alt_text ?? '' });
  return result;
}

export async function getProjects(): Promise<Project[]> {
  return read<Project[]>('projects');
}
async function read<T>(path: string): Promise<T> { const response = await fetch(`${import.meta.env.VITE_API_BASE_URL ?? ''}/api/content/${path}`); if (!response.ok) throw new Error('Content unavailable'); return response.json() as Promise<T>; }
