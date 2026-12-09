import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import {
  createExperience, deleteExperience, experiences, updateExperience,
  type ContentStatus, type Experience,
} from './adminService';

export function ExperienceEditor() {
  const [title, setTitle] = useState('');
  const [organisation, setOrganisation] = useState('');
  const [description, setDescription] = useState('');
  const [status, setStatus] = useState<ContentStatus>('draft');
  const [displayOrder, setDisplayOrder] = useState(0);
  const client = useQueryClient();

  const list = useQuery({ queryKey: ['admin-experiences'], queryFn: experiences, retry: false });
  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-experiences'] }),
      client.invalidateQueries({ queryKey: ['public', 'experiences'] }),
    ]);
  };
  const create = useMutation({
    mutationFn: () => createExperience({ title, organisation, description: description || null, status, displayOrder }),
    onSuccess: async () => { setTitle(''); setOrganisation(''); setDescription(''); setStatus('draft'); setDisplayOrder(0); await refresh(); },
  });

  return (
    <div>
      {list.isPending && <p role="status">Loading experience…</p>}
      {list.isError && <p role="alert">Unable to load experience.</p>}
      <ul className="cms-list">{list.data?.map((item) => <ExperienceRow key={item.id} item={item} onChanged={refresh} />)}</ul>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); if (title.trim() && organisation.trim()) create.mutate(); }}>
        <label>Role / title<input value={title} maxLength={300} required onChange={(e) => setTitle(e.target.value)} /></label>
        <label>Organisation<input value={organisation} maxLength={300} required onChange={(e) => setOrganisation(e.target.value)} /></label>
        <label>Description<textarea value={description} maxLength={5000} onChange={(e) => setDescription(e.target.value)} /></label>
        <label>Display order<input type="number" value={displayOrder} onChange={(e) => setDisplayOrder(Number(e.target.value))} /></label>
        <label>Publication<select value={status} onChange={(e) => setStatus(e.target.value as ContentStatus)}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <button className="button button--primary" disabled={create.isPending}>Add experience</button>
        {create.isError && <p role="alert">Unable to add experience.</p>}
      </form>
    </div>
  );
}

function ExperienceRow({ item, onChanged }: { item: Experience; onChanged: () => Promise<void> }) {
  const [value, setValue] = useState(item);
  const save = useMutation({ mutationFn: updateExperience, onSuccess: onChanged });
  const remove = useMutation({ mutationFn: () => deleteExperience(value.id), onSuccess: onChanged });
  return (
    <li>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); save.mutate(value); }}>
        <label>Role / title<input value={value.title} maxLength={300} required onChange={(e) => setValue({ ...value, title: e.target.value })} /></label>
        <label>Organisation<input value={value.organisation} maxLength={300} required onChange={(e) => setValue({ ...value, organisation: e.target.value })} /></label>
        <label>Description<textarea value={value.description ?? ''} maxLength={5000} onChange={(e) => setValue({ ...value, description: e.target.value })} /></label>
        <label>Display order<input type="number" value={value.displayOrder} onChange={(e) => setValue({ ...value, displayOrder: Number(e.target.value) })} /></label>
        <label>Publication<select value={value.status} onChange={(e) => setValue({ ...value, status: e.target.value as ContentStatus })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <div style={{ display: 'flex', gap: '0.75rem' }}>
          <button disabled={save.isPending}>Save changes</button>
          <button type="button" disabled={remove.isPending} onClick={() => { if (window.confirm('Delete this experience entry?')) remove.mutate(); }}>Delete</button>
        </div>
        {save.isSuccess && <p role="status">Saved.</p>}
        {(save.isError || remove.isError) && <p role="alert">Unable to update experience.</p>}
      </form>
    </li>
  );
}
