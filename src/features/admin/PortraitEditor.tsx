import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { mediaItems, portraitSettings, savePortrait, type Media, type PortraitSettings } from './adminService';

export function PortraitEditor() {
  const profile = useQuery({ queryKey: ['admin-portrait'], queryFn: portraitSettings, retry: false });
  const media = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  if (profile.isPending || media.isPending) return <p role="status">Loading portrait settings…</p>;
  if (profile.isError || media.isError) return <p role="alert">Unable to load portrait settings.</p>;
  return <PortraitForm initial={profile.data} media={media.data} />;
}

function PortraitForm({ initial, media }: { initial: PortraitSettings; media: Media[] }) {
  const [value, setValue] = useState(initial); const client = useQueryClient();
  const save = useMutation({ mutationFn: savePortrait, onSuccess: async () => { await Promise.all([client.invalidateQueries({ queryKey: ['home'] }), client.invalidateQueries({ queryKey: ['admin-portrait'] })]); } });
  const images = media.filter((item) => item.status === 'published' && ['image/jpeg', 'image/png', 'image/webp'].includes(item.mimeType));
  return <form className="contact-form" onSubmit={(event) => { event.preventDefault(); save.mutate(value); }}>
    <p>Upload and publish an image in Media before selecting it here.</p>
    <label>Portrait image<select value={value.mediaId ?? ''} onChange={(event) => { const selected = images.find((item) => item.id === event.target.value); setValue({ ...value, mediaId: selected?.id ?? null, alt: selected?.altText ?? value.alt }); }}><option value="">No portrait — use monogram</option>{images.map((item) => <option key={item.id} value={item.id}>{item.name}</option>)}</select></label>
    <label>Alternative text<input value={value.alt ?? ''} onChange={(event) => setValue({ ...value, alt: event.target.value })} maxLength={500} required={value.mediaId !== null} /></label>
    <label className="cms-checkbox"><input type="checkbox" checked={value.visible} onChange={(event) => setValue({ ...value, visible: event.target.checked })} /> Show portrait</label>
    <label>Horizontal position ({value.positionX}%)<input type="range" min="0" max="100" value={value.positionX} onChange={(event) => setValue({ ...value, positionX: Number(event.target.value) })} /></label>
    <label>Vertical position ({value.positionY}%)<input type="range" min="0" max="100" value={value.positionY} onChange={(event) => setValue({ ...value, positionY: Number(event.target.value) })} /></label>
    <label>Layout<select value={value.layout} onChange={(event) => setValue({ ...value, layout: event.target.value as PortraitSettings['layout'] })}><option value="editorial">Editorial</option><option value="framed">Framed</option></select></label>
    <button disabled={save.isPending}>Save portrait settings</button>{save.isSuccess && <p role="status">Portrait settings saved.</p>}{save.isError && <p role="alert">Unable to save portrait settings. Check that the selected image is published.</p>}
  </form>;
}
