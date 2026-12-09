import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { mediaItems, resumeSettings, saveResume, type Media } from './adminService';

export function ResumeEditor() {
  const current = useQuery({ queryKey: ['admin-resume'], queryFn: resumeSettings, retry: false });
  const media = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  if (current.isPending || media.isPending) return <p role="status">Loading résumé settings…</p>;
  if (current.isError || media.isError) return <p role="alert">Unable to load résumé settings.</p>;
  return <ResumeForm initial={current.data.mediaId} media={media.data} />;
}
function ResumeForm({ initial, media }: { initial: string | null; media: Media[] }) {
  const [selected, setSelected] = useState(initial ?? ''); const client = useQueryClient();
  const save = useMutation({ mutationFn: saveResume, onSuccess: async () => { await Promise.all([client.invalidateQueries({ queryKey: ['resume'] }), client.invalidateQueries({ queryKey: ['admin-resume'] })]); } });
  const pdfs = media.filter((item) => item.status === 'published' && item.mimeType === 'application/pdf');
  return <form className="contact-form" onSubmit={(event) => { event.preventDefault(); save.mutate(selected || null); }}><p>Upload and publish a PDF in Media before selecting it here.</p><label>Résumé PDF<select value={selected} onChange={(event) => setSelected(event.target.value)}><option value="">No résumé</option>{pdfs.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label><button disabled={save.isPending}>Save résumé</button>{save.isSuccess && <p role="status">Résumé settings saved.</p>}{save.isError && <p role="alert">Unable to save résumé settings.</p>}</form>;
}
