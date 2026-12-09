import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { createSkill, logout, skills, upload } from './adminService';
import { SkillEditor } from './SkillEditor';
import { MediaList } from './MediaList';
import { PortraitEditor } from './PortraitEditor';
import { ResumeEditor } from './ResumeEditor';
import { GalleryEditor } from './GalleryEditor';
import { ProjectSeoEditor } from './ProjectSeoEditor';
export default function AdminPage() {
  const client = useQueryClient(); const navigate = useNavigate(); const [name, setName] = useState(''); const [file, setFile] = useState<File | null>(null); const [alt, setAlt] = useState('');
  const list = useQuery({ queryKey: ['admin-skills'], queryFn: skills, retry: false });
  const create = useMutation({ mutationFn: createSkill, onSuccess: async () => { setName(''); await client.invalidateQueries({ queryKey: ['admin-skills'] }); } });
  const media = useMutation({ mutationFn: ({ selected, description }: { selected: File; description: string }) => upload(selected, description), onSuccess: async () => { setFile(null); setAlt(''); await client.invalidateQueries({ queryKey: ['admin-media'] }); } });
  async function signOut() { try { await logout(); client.clear(); navigate('/admin/login'); } catch { /* Preserve session state if logout fails. */ } }
  return <main className="container section"><p className="eyebrow">Private workspace</p><h1 className="display">Administration</h1><button onClick={signOut}>Sign out</button><section><h2>Portrait</h2><PortraitEditor /></section><section><h2>Résumé</h2><ResumeEditor /></section><section><h2>Project galleries</h2><GalleryEditor /></section><section><h2>Project SEO</h2><ProjectSeoEditor /></section><section><h2>Skills</h2>{list.isPending && <p role="status">Loading skills…</p>}{list.isError && <p role="alert">Unable to load skills.</p>}<ul>{list.data?.map((item) => <SkillEditor key={item.id} skill={item} />)}</ul><form onSubmit={(event) => { event.preventDefault(); if (name.trim()) create.mutate(name); }}><label>New skill <input value={name} onChange={(event) => setName(event.target.value)} maxLength={200} required /></label><button disabled={create.isPending}>Save draft</button>{create.isError && <p role="alert">Unable to save skill.</p>}</form></section><section><h2>Media</h2><p>Uploads are saved as drafts.</p><MediaList /><form onSubmit={(event) => { event.preventDefault(); if (file) media.mutate({ selected: file, description: alt }); }}><label>File <input type="file" accept="image/png,image/jpeg,image/webp,application/pdf" onChange={(event) => setFile(event.target.files?.[0] ?? null)} required /></label><label>Alt text <input value={alt} onChange={(event) => setAlt(event.target.value)} maxLength={500} /></label><button disabled={!file || media.isPending}>Upload draft</button>{media.isError && <p role="alert">Unable to upload file.</p>}{media.isSuccess && <p role="status">Draft uploaded.</p>}</form></section></main>;
}
