import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useState } from 'react';
import {
  adminProject, adminProjects, createProject, deleteProject, updateProject,
  type AdminProjectDetail, type ContentStatus, type ProjectPayload,
} from './adminService';

const emptyPayload: ProjectPayload = {
  title: '', slug: '', shortDescription: '', overview: '', problemStatement: '',
  solution: '', contributions: '', architecture: '', challenges: '', lessonsLearned: '',
  projectType: '', projectState: '', repositoryUrl: '', liveDemoUrl: '',
  status: 'draft', featured: false, displayOrder: 0, features: [], technologies: [],
};

function toSlug(text: string) {
  return text.toLowerCase().trim().replace(/[^a-z0-9]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 200);
}

export function ProjectsEditor() {
  const [selected, setSelected] = useState<string>('new');
  const [notice, setNotice] = useState<string | null>(null);
  const list = useQuery({ queryKey: ['admin-projects'], queryFn: adminProjects, retry: false });
  const detail = useQuery({
    queryKey: ['admin-project', selected],
    queryFn: () => adminProject(selected),
    enabled: selected !== 'new',
    retry: false,
  });

  if (list.isPending) return <p role="status">Loading projects…</p>;
  if (list.isError) return <p role="alert">Unable to load projects.</p>;

  return (
    <div className="contact-form">
      <label>
        Select project to edit or create new
        <select value={selected} onChange={(e) => { setNotice(null); setSelected(e.target.value); }}>
          <option value="new">+ New project</option>
          {list.data.map((item) => (
            <option key={item.id} value={item.id}>{item.title} ({item.status})</option>
          ))}
        </select>
      </label>
      {notice && <p role="status">{notice}</p>}
      {selected !== 'new' && detail.isPending && <p role="status">Loading project details…</p>}
      {selected !== 'new' && detail.isError && <p role="alert">Unable to load project details.</p>}
      {selected === 'new' && <ProjectForm key="new" initial={emptyPayload} onSaved={(id) => { setNotice('Project created.'); setSelected(id); }} />}
      {selected !== 'new' && detail.data && (
        <ProjectForm
          key={detail.data.id}
          projectId={detail.data.id}
          initial={detail.data}
          onDeleted={() => { setNotice('Project deleted.'); setSelected('new'); }}
        />
      )}
    </div>
  );
}

function ProjectForm({
  projectId,
  initial,
  onSaved,
  onDeleted,
}: {
  projectId?: string;
  initial: ProjectPayload | AdminProjectDetail;
  onSaved?: (id: string) => void;
  onDeleted?: () => void;
}) {
  const [value, setValue] = useState<ProjectPayload>({
    ...emptyPayload,
    ...initial,
    shortDescription: initial.shortDescription ?? '',
    overview: initial.overview ?? '',
    problemStatement: initial.problemStatement ?? '',
    solution: initial.solution ?? '',
    contributions: initial.contributions ?? '',
    architecture: initial.architecture ?? '',
    challenges: initial.challenges ?? '',
    lessonsLearned: initial.lessonsLearned ?? '',
    projectType: initial.projectType ?? '',
    projectState: initial.projectState ?? '',
    repositoryUrl: initial.repositoryUrl ?? '',
    liveDemoUrl: initial.liveDemoUrl ?? '',
  });
  const [featuresText, setFeaturesText] = useState(initial.features.join('\n'));
  const [techText, setTechText] = useState(initial.technologies.join(', '));
  const client = useQueryClient();

  const invalidate = async () => {
    await Promise.all([
      client.invalidateQueries({ queryKey: ['admin-projects'] }),
      ...(projectId ? [client.invalidateQueries({ queryKey: ['admin-project', projectId] })] : []),
      client.invalidateQueries({ queryKey: ['projects'] }),
      client.invalidateQueries({ queryKey: ['project-relations'] }),
    ]);
  };

  const save = useMutation({
    mutationFn: async () => {
      const payload: ProjectPayload = {
        ...value,
        features: featuresText.split('\n').map((s) => s.trim()).filter(Boolean),
        technologies: techText.split(',').map((s) => s.trim()).filter(Boolean),
      };
      if (projectId) {
        await updateProject(projectId, payload);
        return projectId;
      }
      const created = await createProject(payload);
      return created.id;
    },
    onSuccess: async (id) => {
      await invalidate();
      onSaved?.(id);
    },
  });

  const remove = useMutation({
    mutationFn: async () => {
      if (projectId) await deleteProject(projectId);
    },
    onSuccess: async () => {
      await invalidate();
      onDeleted?.();
    },
  });

  return (
    <form className="contact-form" onSubmit={(e) => { e.preventDefault(); save.mutate(); }}>
      <label>Title<input value={value.title} maxLength={300} required onChange={(e) => {
        const title = e.target.value;
        setValue({ ...value, title, slug: !projectId && (!value.slug || value.slug === toSlug(value.title)) ? toSlug(title) : value.slug });
      }} /></label>
      <label>Slug<input value={value.slug} maxLength={200} pattern="[a-z0-9]+(-[a-z0-9]+)*" required onChange={(e) => setValue({ ...value, slug: e.target.value })} /></label>
      <label>Project type<input value={value.projectType ?? ''} maxLength={200} onChange={(e) => setValue({ ...value, projectType: e.target.value })} /></label>
      <label>Project state<input value={value.projectState ?? ''} maxLength={100} onChange={(e) => setValue({ ...value, projectState: e.target.value })} /></label>
      <label>Short description<textarea value={value.shortDescription ?? ''} maxLength={1000} onChange={(e) => setValue({ ...value, shortDescription: e.target.value })} /></label>
      <label>Overview<textarea value={value.overview ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, overview: e.target.value })} /></label>
      <label>Problem statement<textarea value={value.problemStatement ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, problemStatement: e.target.value })} /></label>
      <label>Solution<textarea value={value.solution ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, solution: e.target.value })} /></label>
      <label>Contributions<textarea value={value.contributions ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, contributions: e.target.value })} /></label>
      <label>Architecture<textarea value={value.architecture ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, architecture: e.target.value })} /></label>
      <label>Challenges<textarea value={value.challenges ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, challenges: e.target.value })} /></label>
      <label>Lessons learned<textarea value={value.lessonsLearned ?? ''} maxLength={20000} onChange={(e) => setValue({ ...value, lessonsLearned: e.target.value })} /></label>
      <label>Repository URL<input type="url" value={value.repositoryUrl ?? ''} maxLength={2048} onChange={(e) => setValue({ ...value, repositoryUrl: e.target.value })} /></label>
      <label>Live demo URL<input type="url" value={value.liveDemoUrl ?? ''} maxLength={2048} onChange={(e) => setValue({ ...value, liveDemoUrl: e.target.value })} /></label>
      <label>Technologies (comma-separated)<input value={techText} onChange={(e) => setTechText(e.target.value)} /></label>
      <label>Features (one per line)<textarea value={featuresText} onChange={(e) => setFeaturesText(e.target.value)} /></label>
      <label className="cms-checkbox"><input type="checkbox" checked={value.featured} onChange={(e) => setValue({ ...value, featured: e.target.checked })} /> Featured on home page</label>
      <label>Display order<input type="number" value={value.displayOrder} onChange={(e) => setValue({ ...value, displayOrder: Number(e.target.value) })} /></label>
      <label>Publication<select value={value.status} onChange={(e) => setValue({ ...value, status: e.target.value as ContentStatus })}><option value="draft">Draft</option><option value="published">Published</option><option value="archived">Archived</option></select></label>
      <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap' }}>
        <button className="button button--primary" disabled={save.isPending}>{projectId ? 'Save project' : 'Create project'}</button>
        {projectId && (
          <button
            type="button"
            className="button button--secondary"
            disabled={remove.isPending}
            onClick={() => { if (window.confirm('Delete this project?')) remove.mutate(); }}
          >
            Delete project
          </button>
        )}
      </div>
      {save.isSuccess && <p role="status">Project saved.</p>}
      {(save.isError || remove.isError) && <p role="alert">Unable to update project.</p>}
    </form>
  );
}
