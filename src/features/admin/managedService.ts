import { apiUrl } from '../../lib/apiUrl';

export type RecordValue = string | number | boolean | null;
export type CmsRecord = { id: string; [key: string]: RecordValue };
export async function managedList(kind: string): Promise<CmsRecord[]> {
  const response = await fetch(apiUrl(`/api/admin/manage/${kind}`), { credentials: 'include' });
  if (!response.ok) throw new Error('Unable to load records.');
  return response.json() as Promise<CmsRecord[]>;
}
export async function managedWrite(kind: string, method: 'POST' | 'PUT' | 'DELETE', record: CmsRecord): Promise<void> {
  const csrf = await fetch(apiUrl('/api/auth/csrf'), { credentials: 'include' });
  if (!csrf.ok) throw new Error('Session unavailable.');
  const token = (await csrf.json()) as { token: string };
  const response = await fetch(
    apiUrl(`/api/admin/manage/${kind}${method === 'POST' ? '' : `/${encodeURIComponent(record.id)}`}`),
    {
      method,
      credentials: 'include',
      headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token.token },
      body: method === 'DELETE' ? undefined : JSON.stringify(record),
    },
  );
  if (!response.ok) {
    const body = (await response.json().catch(() => null)) as { error?: string } | null;
    throw new Error(body?.error || 'Unable to save. Check the values and try again.');
  }
}
