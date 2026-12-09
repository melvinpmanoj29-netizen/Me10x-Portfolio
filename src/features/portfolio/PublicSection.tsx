import { useQuery } from '@tanstack/react-query';
import { Award, Braces, BriefcaseBusiness, GraduationCap, Sparkles } from 'lucide-react';
import { getPublicItems } from './publicService';

type Table = Parameters<typeof getPublicItems>[0];
const icons = { skills: Braces, achievements: Award, experiences: BriefcaseBusiness, education: GraduationCap, services: Sparkles };
export function PublicSection({ table, title, description, page = false }: { table: Table; title: string; description?: string | null; page?: boolean }) {
  const { data, isLoading, isError, refetch } = useQuery({ queryKey: ['public', table], queryFn: () => getPublicItems(table) });
  const timeline = table === 'experiences' || table === 'education';
  const Icon = icons[table];
  return <section className="container section" id={table}><header className="public-heading"><p className="eyebrow">{table === 'experiences' ? 'Career' : table === 'education' ? 'Learning' : table === 'achievements' ? 'Recognition' : 'Explore'}</p>{page ? <h1 className="display page-title">{title}</h1> : <h2 className="display">{title}</h2>}{description && <p className="muted">{description}</p>}</header>{isLoading && <p className="state" role="status">Loading content…</p>}{isError && <div className="state state--error" role="alert"><p>Content is currently unavailable.</p><button className="text-link" onClick={() => void refetch()}>Try again</button></div>}{data?.length === 0 && <p className="state muted">No published entries yet.</p>}<div className={timeline ? 'public-timeline' : `public-grid public-grid--${table}`}>{data?.map((item, index) => <article className={timeline ? 'public-timeline__entry' : 'public-card'} key={item.id}>{!timeline && <div className="card-top"><Icon size={20} strokeWidth={1.4} aria-hidden="true" /><span>{String(index + 1).padStart(2, '0')}</span></div>}<h3>{item.title ?? item.name ?? item.qualification}</h3>{item.is_learning && <p className="eyebrow">Currently learning</p>}{(item.organisation || item.institution) && <p className="public-card__detail">{item.organisation ?? item.institution}</p>}{item.description && <p className="muted">{item.description}</p>}</article>)}</div></section>;
}
