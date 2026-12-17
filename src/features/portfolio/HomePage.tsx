import { Hero } from './Hero';
import { PublicSection } from './PublicSection';
import { ContactForm } from './ContactForm';
import { useQuery } from '@tanstack/react-query';
import { ArrowUpRight } from 'lucide-react';
import { getHome } from './homeService';
import { Link } from 'react-router-dom';
import { getProjects } from '../projects/projectService';
import { usePageSeo } from '../../lib/usePageSeo';
import '../../styles/hero.css';
import { lazy, Suspense } from 'react';
const GitHubActivity = lazy(() => import('./GitHubActivity'));
export default function HomePage() {
  const { data, isLoading, isError, refetch } = useQuery({ queryKey: ['home'], queryFn: getHome });
  const projects = useQuery({ queryKey: ['projects'], queryFn: getProjects });
  usePageSeo({ title: data?.profile ? `${data.profile.full_name} | ${data.profile.brand_name}` : 'ME10X | Melvin P Manoj', description: data?.profile?.bio || 'Portfolio of Melvin P Manoj, full stack developer and engineering student.', path: '/', structured: data?.profile ? { '@context': 'https://schema.org', '@type': 'Person', name: data.profile.full_name, jobTitle: data.profile.headline ?? '' } : undefined });
  if (isLoading) return <p className="container section state" role="status">Loading portfolio…</p>;
  if (isError || !data) return <div className="container section state state--error" role="alert"><p>Portfolio content is currently unavailable.</p><button className="text-link" onClick={() => void refetch()}>Try again</button></div>;
  const profile = data.profile;
  return <>{profile && <Hero profile={profile} />}{data.sections.map((section) => {
    const key = section.section_key;
    if (key === 'about') return profile?.bio ? <section className="container section about-section" id="about" key={key}><header className="public-heading"><p className="eyebrow">Behind the work</p><h2 className="display">{section.title ?? 'About me'}</h2></header><div className="about-section__body"><span className="about-mark" aria-hidden="true">M<span>✦</span></span><p>{profile.bio}</p></div></section> : null;
    if (key === 'github') return <Suspense key={key} fallback={<p className="container muted">Loading activity…</p>}><GitHubActivity title={section.title} description={section.description}/></Suspense>;
    if (key === 'contact') return <ContactForm key={key} />;
    if (key === 'projects') return <section className="container section" id="projects" key={key}><header className="public-heading"><p className="eyebrow">Selected work</p><h2 className="display">{section.title ?? 'Featured projects'}</h2><p className="muted">{section.description}</p></header>{projects.isLoading && <p role="status">Loading projects…</p>}{projects.isError && <div className="state state--error" role="alert"><p>Projects are currently unavailable.</p><button className="text-link" onClick={() => void projects.refetch()}>Try again</button></div>}<div className="public-grid public-grid--projects">{projects.data?.filter((item) => item.featured).map((item) => <article className="public-card project-card" key={item.id}>{item.cover_id && <img className="project-cover" src={`${import.meta.env.VITE_API_BASE_URL??''}/api/media/${item.cover_id}`} alt={item.cover_alt||item.title} loading="lazy"/>}<div className="card-top"><span>{item.project_type || 'Featured project'}</span><ArrowUpRight size={18} aria-hidden="true" /></div><h3><Link to={`/projects/${item.slug}`}>{item.title}</Link></h3><p className="muted">{item.short_description}</p><Link className="text-link" to={`/projects/${item.slug}`}>View project →</Link></article>)}</div>{projects.data && !projects.data.some((item) => item.featured) && <p className="muted">No featured projects yet.</p>}<Link className="button button--secondary section-action" to="/projects">View all projects</Link></section>;
    if (key === 'skills' || key === 'experiences' || key === 'education' || key === 'achievements' || key === 'services') return <PublicSection key={key} table={key} title={section.title ?? key} description={section.description} />;
    return null;
  })}</>;
}
