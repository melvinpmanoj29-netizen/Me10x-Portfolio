import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { mediaItems, updateMediaStatus } from './adminService';

export function MediaList() {
  const client = useQueryClient();
  const list = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  const update = useMutation({ mutationFn: ({ id, status }: { id: string; status: string }) => updateMediaStatus(id, status), onSuccess: () => client.invalidateQueries({ queryKey: ['admin-media'] }) });
  if (list.isPending) return <p role="status">Loading media…</p>;
  if (list.isError) return <p role="alert">Unable to load media.</p>;
  return <>{list.data.length === 0 && <p>No media uploaded.</p>}<ul>{list.data.map((item) => <li key={item.id}><span>{item.name} — {item.status}</span>{item.status !== 'published' && <button disabled={update.isPending} onClick={() => { if (window.confirm('Publish this file for public access?')) update.mutate({ id: item.id, status: 'published' }); }}>Publish</button>}{item.status === 'published' && <button disabled={update.isPending} onClick={() => update.mutate({ id: item.id, status: 'draft' })}>Unpublish</button>}</li>)}</ul>{update.isError && <p role="alert">Unable to change media status.</p>}</>;
}
