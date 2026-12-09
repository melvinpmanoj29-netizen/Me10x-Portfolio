import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import {
  createEducation, deleteEducation, educationItems, updateEducation,
  type ContentStatus, type Education,
} from './adminService';

export function EducationEditor() {
  const [qualification, setQualification] = useState('');
  const [institution, setInstitution] = useState('');
  const [description, setDescription] = useState('');
  const [status, setStatus] = useState<ContentStatus>('draft');
  const [displayOrder, setDisplayOrder] = useState(0);
  const client = useQueryClient();

  const list = useQuery({ queryKey: ['admin-education'], queryFn: educationItems, retry: false });
  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-education'] }),
      client.invalidateQueries({ queryKey: ['public', 'education'] }),
    ]);
  };
  const create = useMutation({
    mutationFn: () => createEducation({ qualification, institution, description: description || null, status, displayOrder }),
    onSuccess: async () => { setQualification(''); setInstitution(''); setDescription(''); setStatus('draft'); setDisplayOrder(0); await refresh(); },
  });

  return (
    <div>
      {list.isPending && <p role="status">Loading education…</p>}
      {list.isError && <p role="alert">Unable to load education.</p>}
      <ul className="cms-list">{list.data?.map((item) => <EducationRow key={item.id} item={item} onChanged={refresh} />)}</ul>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); if (qualification.trim() && institution.trim()) create.mutate(); }}>
        <label>Qualification<input value={qualification} maxLength={300} required onChange={(e) => setQualification(e.target.value)} /></label>
        <label>Institution<input value={institution} maxLength={300} required onChange={(e) => setInstitution(e.target.value)} /></label>
        <label>Description<textarea value={description} maxLength={5000} onChange={(e) => setDescription(e.target.value)} /></label>
        <label>Display order<input type="number" value={displayOrder} onChange={(e) => setDisplayOrder(Number(e.target.value))} /></label>
        <label>Publication<select value={status} onChange={(e) => setStatus(e.target.value as ContentStatus)}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <button className="button button--primary" disabled={create.isPending}>Add education</button>
        {create.isError && <p role="alert">Unable to add education.</p>}
      </form>
    </div>
  );
}

function EducationRow({ item, onChanged }: { item: Education; onChanged: () => Promise<void> }) {
  const [value, setValue] = useState(item);
  const save = useMutation({ mutationFn: updateEducation, onSuccess: onChanged });
  const remove = useMutation({ mutationFn: () => deleteEducation(value.id), onSuccess: onChanged });
  return (
    <li>
      <form className="contact-form" onSubmit={(e) => { e.preventDefault(); save.mutate(value); }}>
        <label>Qualification<input value={value.qualification} maxLength={300} required onChange={(e) => setValue({ ...value, qualification: e.target.value })} /></label>
        <label>Institution<input value={value.institution} maxLength={300} required onChange={(e) => setValue({ ...value, institution: e.target.value })} /></label>
        <label>Description<textarea value={value.description ?? ''} maxLength={5000} onChange={(e) => setValue({ ...value, description: e.target.value })} /></label>
        <label>Display order<input type="number" value={value.displayOrder} onChange={(e) => setValue({ ...value, displayOrder: Number(e.target.value) })} /></label>
        <label>Publication<select value={value.status} onChange={(e) => setValue({ ...value, status: e.target.value as ContentStatus })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <div style={{ display: 'flex', gap: '0.75rem' }}>
          <button disabled={save.isPending}>Save changes</button>
          <button type="button" disabled={remove.isPending} onClick={() => { if (window.confirm('Delete this education entry?')) remove.mutate(); }}>Delete</button>
        </div>
        {save.isSuccess && <p role="status">Saved.</p>}
        {(save.isError || remove.isError) && <p role="alert">Unable to update education.</p>}
      </form>
    </li>
  );
}
