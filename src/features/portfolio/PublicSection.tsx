import { AcademicPerformance } from './AcademicPerformance';
import { SkillCards } from './SkillCards';
import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { apiUrl } from '../../lib/apiUrl';
import { getPublicItems, type PublicItem } from './publicService';
import { AchievementViewer } from './AchievementViewer';

type Table = Parameters<typeof getPublicItems>[0];
export function PublicSection({ table, title, description, page = false }: { table: Table; title: string; description?: string | null; page?: boolean }) {
  const { data, isLoading, isError, refetch } = useQuery({ queryKey: ['public', table], queryFn: () => getPublicItems(table) });
  const [selected, setSelected] = useState<PublicItem | null>(null);
  const timeline = table === 'experiences' || table === 'education';
  return <section className="container section" id={table}><header className="public-heading">{table === 'skills' && <p className="eyebrow">Technical expertise</p>}{page ? <h1 className="display page-title">{title}</h1> : <h2 className="display">{title}</h2>}{description && <p className="muted">{description}</p>}</header>{isLoading && <p className="state" role="status">Loading content…</p>}{isError && <div className="state state--error" role="alert"><p>Content is currently unavailable.</p><button className="text-link" onClick={() => void refetch()}>Try again</button></div>}{data?.length === 0 && <p className="state muted">No published entries yet.</p>}{table === 'skills' ? <SkillCards items={data ?? []} /> : <><div className={timeline ? 'public-timeline' : `public-grid public-grid--${table}`}>{data?.map((item) => <article className={timeline ? 'public-timeline__entry' : 'public-card'} key={item.id}>{item.media_id && <div className="public-card__media"><img src={apiUrl(`/api/media/${encodeURIComponent(item.media_id)}`)} alt={item.media_alt || item.title || 'Certificate image'} loading="lazy" /></div>}<h3>{table === 'achievements' ? <button className="achievement-title" onClick={() => setSelected(item)}>{item.title}</button> : item.title ?? item.name ?? item.qualification}</h3>{item.is_learning && <p className="skill-learning">Currently learning</p>}{(item.organisation || item.institution) && <p className="public-card__detail">{item.organisation ?? item.institution}</p>}{item.description && <p className="muted">{item.description}</p>}{table === 'education' && <AcademicPerformance score={item.cgpa} scale={item.cgpa_scale} semester={item.cgpa_semester} updated={item.cgpa_updated_at}/>}{table === 'achievements' && <button className="text-link" onClick={() => setSelected(item)}>View details</button>}</article>)}</div></>}{selected && <AchievementViewer item={selected} onClose={() => setSelected(null)} />}</section>;
}
