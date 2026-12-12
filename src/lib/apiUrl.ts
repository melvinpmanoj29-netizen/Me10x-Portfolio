export function apiUrl(path: string): string {
  const apiBase = (import.meta.env.VITE_API_BASE_URL ?? '').trim().replace(/\/+$/, '');
  return `${apiBase}${path.startsWith('/') ? path : `/${path}`}`;
}
