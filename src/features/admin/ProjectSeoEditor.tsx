import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import { adminProjects, saveProjectSeo, type AdminProject } from './adminService';

export function ProjectSeoEditor() {
  const [selected, setSelected] = useState(''); const projects = useQuery({ queryKey: ['admin-projects'], queryFn: adminProjects, retry: false });
  if (projects.isPending) return <p role="status">Loading projects…</p>;
  if (projects.isError) return <p role="alert">Unable to load projects.</p>;
  const project = projects.data.find((item) => item.id === selected);
  return <div className="contact-form"><label>Project<select value={selected} onChange={(event) => setSelected(event.target.value)}><option value="">Select a project</option>{projects.data.map((item) => <option key={item.id} value={item.id}>{item.title} ({item.status})</option>)}</select></label>{project && <SeoForm key={project.id} project={project} />}</div>;
}
function SeoForm({ project }: { project: AdminProject }) {
  const [title, setTitle] = useState(project.seoTitle ?? ''); const [description, setDescription] = useState(project.seoDescription ?? ''); const client = useQueryClient();
  const save = useMutation({ mutationFn: () => saveProjectSeo(project.id, title, description), onSuccess: async () => { await Promise.all([client.invalidateQueries({ queryKey: ['admin-projects'] }), client.invalidateQueries({ queryKey: ['projects'] })]); } });
  return <form className="contact-form" onSubmit={(event) => { event.preventDefault(); save.mutate(); }}><p>Leave a field empty to use the project title or short description.</p><label>SEO title<input value={title} maxLength={200} onChange={(event) => setTitle(event.target.value)} /></label><label>SEO description<textarea value={description} maxLength={500} onChange={(event) => setDescription(event.target.value)} /></label><button disabled={save.isPending}>Save SEO settings</button>{save.isSuccess && <p role="status">SEO settings saved.</p>}{save.isError && <p role="alert">Unable to save SEO settings.</p>}</form>;
}
