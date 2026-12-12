import { apiUrl } from '../../lib/apiUrl';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useRef, useState } from 'react';
import {
  achievements, createAchievement, deleteAchievement, mediaItems, updateAchievement, updateMediaStatus, upload,
  type Achievement, type ContentStatus, type Media,
} from './adminService';

const IMAGE_TYPES = ['image/jpeg', 'image/png', 'image/webp'];

export function AchievementsEditor({ certificateMode = false }: { certificateMode?: boolean }) {
  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [status, setStatus] = useState<ContentStatus>('draft');
  const [displayOrder, setDisplayOrder] = useState(0);
  const [mediaId, setMediaId] = useState<string>('');
  const [file, setFile] = useState<File | null>(null);
  const fileRef = useRef<HTMLInputElement | null>(null);
  const client = useQueryClient();

  const list = useQuery({ queryKey: ['admin-achievements'], queryFn: achievements, retry: false });
  const media = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  const images = (media.data ?? []).filter((m) => IMAGE_TYPES.includes(m.mimeType));

  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-achievements'] }),
      client.invalidateQueries({ queryKey: ['admin-media'] }),
      client.invalidateQueries({ queryKey: ['public', 'achievements'] }),
    ]);
  };

  const create = useMutation({
    mutationFn: async () => {
      let resolvedMediaId = mediaId || null;
      if (file) {
        const uploaded = await upload(file, title.trim() || file.name);
        resolvedMediaId = uploaded.id;
      }
      if (status === 'published' && resolvedMediaId) {
        const existing = images.find((m) => m.id === resolvedMediaId);
        if (!existing || existing.status !== 'published') {
          await updateMediaStatus(resolvedMediaId, 'published');
        }
      }
      await createAchievement({
        title,
        description: description || null,
        status,
        displayOrder,
        mediaId: resolvedMediaId,
      });
    },
    onSuccess: async () => {
      setTitle('');
      setDescription('');
      setStatus('draft');
      setDisplayOrder(0);
      setMediaId('');
      setFile(null);
      if (fileRef.current) fileRef.current.value = '';
      await refresh();
    },
  });

  const noun = certificateMode ? 'certificate' : 'achievement';

  return (
    <div>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); if (title.trim()) create.mutate(); }}>
        <label>Title<input value={title} maxLength={300} required onChange={(e) => setTitle(e.target.value)} /></label>
        <label>Issuer / description<textarea value={description} maxLength={5000} onChange={(e) => setDescription(e.target.value)} /></label>
        <label>
          Upload {noun} image (PNG, JPEG, WebP)
          <input
            ref={fileRef}
            type="file"
            accept="image/png,image/jpeg,image/webp"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
          />
        </label>
        <label>
          Or select existing image
          <select value={mediaId} onChange={(e) => setMediaId(e.target.value)}>
            <option value="">No image</option>
            {images.map((img) => (
              <option key={img.id} value={img.id}>{img.name} ({img.status})</option>
            ))}
          </select>
        </label>
        <label>Display order<input type="number" value={displayOrder} onChange={(e) => setDisplayOrder(Number(e.target.value))} /></label>
        <label>Publication<select value={status} onChange={(e) => setStatus(e.target.value as ContentStatus)}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <button className="button button--primary" disabled={create.isPending}>
          {create.isPending ? 'Saving…' : certificateMode ? 'Add certificate' : 'Add achievement'}
        </button>
        {create.isError && <p role="alert">Unable to add {noun}.</p>}
      </form>

      {list.isPending && <p role="status">Loading {noun}s…</p>}
      {list.isError && <p role="alert">Unable to load {noun}s.</p>}
      <ul className="cms-list">
        {list.data?.map((item) => (
          <AchievementRow key={item.id} item={item} images={images} noun={noun} onChanged={refresh} />
        ))}
      </ul>
    </div>
  );
}

function AchievementRow({
  item,
  images,
  noun,
  onChanged,
}: {
  item: Achievement;
  images: Media[];
  noun: string;
  onChanged: () => Promise<void>;
}) {
  const [value, setValue] = useState(item);
  const [file, setFile] = useState<File | null>(null);
  const fileRef = useRef<HTMLInputElement | null>(null);
  const attached = images.find((m) => m.id === value.mediaId);

  const save = useMutation({
    mutationFn: async () => {
      let resolvedMediaId = value.mediaId;
      if (file) {
        const uploaded = await upload(file, value.title.trim() || file.name);
        resolvedMediaId = uploaded.id;
      }
      if (value.status === 'published' && resolvedMediaId) {
        const existing = images.find((m) => m.id === resolvedMediaId);
        if (!existing || existing.status !== 'published') {
          await updateMediaStatus(resolvedMediaId, 'published');
        }
      }
      await updateAchievement({ ...value, mediaId: resolvedMediaId });
      setValue((prev) => ({ ...prev, mediaId: resolvedMediaId }));
      setFile(null);
      if (fileRef.current) fileRef.current.value = '';
    },
    onSuccess: onChanged,
  });

  const remove = useMutation({ mutationFn: () => deleteAchievement(value.id), onSuccess: onChanged });

  return (
    <li>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
        <label>Title<input value={value.title} maxLength={300} required onChange={(e) => setValue({ ...value, title: e.target.value })} /></label>
        <label>Issuer / description<textarea value={value.description ?? ''} maxLength={5000} onChange={(e) => setValue({ ...value, description: e.target.value })} /></label>
        {attached && attached.status === 'published' && (
          <img
            className="cms-cert-thumb"
            src={apiUrl(`/api/media/${encodeURIComponent(attached.id)}`)}
            alt={attached.altText || value.title}
          />
        )}
        <label>
          Upload new image (PNG, JPEG, WebP)
          <input
            ref={fileRef}
            type="file"
            accept="image/png,image/jpeg,image/webp"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
          />
        </label>
        <label>
          Selected image
          <select value={value.mediaId ?? ''} onChange={(e) => setValue({ ...value, mediaId: e.target.value || null })}>
            <option value="">No image</option>
            {images.map((img) => (
              <option key={img.id} value={img.id}>{img.name} ({img.status})</option>
            ))}
          </select>
        </label>
        <label>Display order<input type="number" value={value.displayOrder} onChange={(e) => setValue({ ...value, displayOrder: Number(e.target.value) })} /></label>
        <label>Publication<select value={value.status} onChange={(e) => setValue({ ...value, status: e.target.value as ContentStatus })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap' }}>
          <button className="button button--primary" disabled={save.isPending}>Save changes</button>
          {value.mediaId && (
            <button type="button" className="button button--secondary" onClick={() => setValue({ ...value, mediaId: null })}>
              Remove image
            </button>
          )}
          <button
            type="button"
            className="button button--secondary"
            disabled={remove.isPending}
            onClick={() => { if (window.confirm(`Delete this ${noun}?`)) remove.mutate(); }}
          >
            Delete
          </button>
        </div>
        {save.isSuccess && <p role="status">Saved.</p>}
        {(save.isError || remove.isError) && <p role="alert">Unable to update {noun}.</p>}
      </form>
    </li>
  );
}
