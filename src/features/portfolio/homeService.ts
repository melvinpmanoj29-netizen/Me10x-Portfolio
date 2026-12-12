import { apiUrl } from '../../lib/apiUrl';
import type { Profile, HomeData } from './homeTypes';
export type { Profile, HomeData } from './homeTypes';
export async function getHome(): Promise<HomeData> {
  try { return await fetchHome(); } catch (error) {
    if (import.meta.env.DEV && import.meta.env.VITE_USE_PORTRAIT_FIXTURE === 'true') { const { developmentHome } = await import('./developmentFixture'); return developmentHome; }
    throw error;
  }
}
async function fetchHome(): Promise<HomeData> {
  const [profile, sections] = await Promise.all([fetch(apiUrl('/api/content/profile')), fetch(apiUrl('/api/content/sections'))]);
  if (!profile.ok || !sections.ok) throw new Error('Content unavailable');
  const profiles = await profile.json() as Profile[];
  return { profile: profiles[0] ?? null, sections: await sections.json() as HomeData['sections'] };
}
