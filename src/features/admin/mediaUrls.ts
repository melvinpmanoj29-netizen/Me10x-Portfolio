import { apiUrl } from '../../lib/apiUrl';

export const previewUrl = (id: string) => apiUrl(`/api/admin/media/${encodeURIComponent(id)}/preview`);
