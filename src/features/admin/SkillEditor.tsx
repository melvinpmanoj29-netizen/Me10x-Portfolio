import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { deleteSkill, updateSkill, type Skill } from './adminService';

export function SkillEditor({ skill }: { skill: Skill }) {
  const [value, setValue] = useState(skill);
  const client = useQueryClient();
  const refresh = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-skills'] }),
      client.invalidateQueries({ queryKey: ['public', 'skills'] }),
    ]);
  };
  const save = useMutation({ mutationFn: updateSkill, onSuccess: refresh });
  const remove = useMutation({ mutationFn: () => deleteSkill(skill.id), onSuccess: refresh });
  return (
    <li>
      <form className="contact-form" onSubmit={(event) => { event.preventDefault(); save.mutate(value); }}>
        <label>Name<input value={value.name} required maxLength={200} onChange={(event) => setValue({ ...value, name: event.target.value })} /></label>
        <label>Description<textarea value={value.description ?? ''} maxLength={5000} onChange={(event) => setValue({ ...value, description: event.target.value })} /></label>
        <label className="cms-checkbox"><input type="checkbox" checked={value.isLearning} onChange={(event) => setValue({ ...value, isLearning: event.target.checked })} /> Currently learning</label>
        <label>Publication<select value={value.status} onChange={(event) => setValue({ ...value, status: event.target.value })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
        <label>Display order<input type="number" value={value.displayOrder} onChange={(event) => setValue({ ...value, displayOrder: Number(event.target.value) })} /></label>
        <div style={{ display: 'flex', gap: '0.75rem' }}>
          <button disabled={save.isPending}>Save changes</button>
          <button type="button" disabled={remove.isPending} onClick={() => { if (window.confirm('Delete this skill?')) remove.mutate(); }}>Delete</button>
        </div>
        {save.isError && <p role="alert">Unable to save changes.</p>}
        {save.isSuccess && <p role="status">Changes saved.</p>}
        {remove.isError && <p role="alert">Unable to delete skill.</p>}
      </form>
    </li>
  );
}
