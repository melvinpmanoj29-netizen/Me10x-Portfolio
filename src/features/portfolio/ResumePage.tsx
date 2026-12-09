import { useQuery } from '@tanstack/react-query';
import { resumeAvailability, resumeDownloadUrl } from './resumeService';
import { usePageSeo } from '../../lib/usePageSeo';
import { PublicSection } from './PublicSection';
export default function ResumePage() {
  usePageSeo({ title: 'Résumé | ME10X', description: 'Résumé of Melvin P Manoj.', path: '/resume' });
  const { data, isPending, isError, refetch } = useQuery({ queryKey: ['resume'], queryFn: resumeAvailability });
  return <><section className="container section page-intro"><p className="eyebrow">Experience & education</p><h1 className="display page-title">Résumé</h1><p className="muted">A closer look at the experience and education behind the work.</p>{isPending ? <p className="state" role="status">Checking résumé availability…</p> : isError ? <div className="state state--error" role="alert"><p>Résumé is temporarily unavailable.</p><button className="text-link" onClick={() => void refetch()}>Try again</button></div> : data ? <a className="button button--primary" href={resumeDownloadUrl}>Download résumé</a> : <p className="muted">No résumé is currently available.</p>}</section><PublicSection table="experiences" title="Professional experience" /><PublicSection table="education" title="Education" /></>;
}
