import { SectionHeading } from '../../components/ui/SectionHeading';
import { useQuery } from '@tanstack/react-query';
import { ArrowUpRight } from 'lucide-react';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import { apiUrl } from '../../lib/apiUrl';
import { getProjects, getProjectRelations } from './projectService';
import { usePageSeo } from '../../lib/usePageSeo';
export default function ProjectsPage() {
  usePageSeo({ title: 'Projects | ME10X', description: 'Explore projects by Melvin P Manoj.', path: '/projects' });
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState(''); const [technology, setTechnology] = useState('');
  const { data, isLoading, isError, refetch } = useQuery({ queryKey: ['projects'], queryFn: getProjects });
  const relations = useQuery({ queryKey: ['project-relations'], queryFn: getProjectRelations });
  const categories = [...new Set(data?.map((p) => p.project_type).filter((x): x is string => Boolean(x)))];
  const technologies = [...new Set(Object.values(relations.data?.technologies ?? {}).flat())];
  const projects = data?.filter((project) => `${project.title} ${project.short_description ?? ''}`.toLowerCase().includes(search.toLowerCase()) && (!category || project.project_type === category) && (!technology || relations.data?.technologies[project.id]?.includes(technology)));
  return <section className="container section"><SectionHeading eyebrow="Selected work" title="Projects" /><p className="muted">A collection of software, creative work and experiments.</p><div className="project-filters"><label htmlFor="project-search">Search projects<input id="project-search" type="search" value={search} onChange={(event) => setSearch(event.target.value)} /></label><label>Category<select value={category} onChange={(e) => setCategory(e.target.value)}><option value="">All categories</option>{categories.map((x) => <option key={x}>{x}</option>)}</select></label><label>Technology<select value={technology} onChange={(e) => setTechnology(e.target.value)}><option value="">All technologies</option>{technologies.map((x) => <option key={x}>{x}</option>)}</select></label></div>{isLoading && <p className="state" role="status">Loading projects…</p>}{(isError || relations.isError) && <div className="state state--error" role="alert"><p>Some project content is currently unavailable.</p><button className="text-link" onClick={() => { void refetch(); void relations.refetch(); }}>Try again</button></div>}{projects?.length === 0 && <p className="state">No projects found.</p>}<div className="public-grid public-grid--projects">{projects?.map((project) => <article className="public-card project-card" key={project.id}>{project.cover_id && <img className="project-cover" src={apiUrl(`/api/media/${project.cover_id}`)} alt={project.cover_alt||project.title} loading="lazy"/>}<div className="card-top"><span>{project.project_type || 'Project'}</span><ArrowUpRight size={18} aria-hidden="true" /></div><h2><Link to={`/projects/${project.slug}`}>{project.title}</Link></h2><p className="muted">{project.short_description}</p><p className="public-card__detail">{relations.data?.technologies[project.id]?.join(' · ')}</p><Link className="text-link" to={`/projects/${project.slug}`}>View project →</Link></article>)}</div></section>;
}
