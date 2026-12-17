import { apiUrl } from '../../lib/apiUrl';

export interface PublicItem { id: string; category?: string | null; issuer?: string | null; kind?: string | null; earned_date?: string | null; expiration_date?: string | null; credential_id?: string | null; verification_url?: string | null; detail?: string | null; outcomes?: string | null; associated_skills?: string | null; pdf_id?: string | null; title?: string; name?: string; description?: string | null; organisation?: string; institution?: string; qualification?: string; cgpa?: number | null; cgpa_scale?: number | null; cgpa_semester?: number | null; cgpa_updated_at?: string | null; is_learning?: boolean; media_id?: string | null; media_alt?: string | null; }
export async function getPublicItems(table: 'skills' | 'achievements' | 'experiences' | 'education' | 'services'): Promise<PublicItem[]> {
  const response = await fetch(apiUrl(`/api/content/${table}`));
  if (!response.ok) throw new Error('Portfolio content is unavailable');
  return response.json() as Promise<PublicItem[]>;
}
