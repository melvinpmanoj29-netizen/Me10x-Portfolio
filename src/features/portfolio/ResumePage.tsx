import { useQuery } from '@tanstack/react-query';
import { Download } from 'lucide-react';
import { useState } from 'react';
import { buildResume } from './resumeBuilderService';
import { usePageSeo } from '../../lib/usePageSeo';
import './resume.css';

export default function ResumePage() {
  usePageSeo({ title: 'Résumé | ME10X', description: 'Current résumé generated from published portfolio content.', path: '/resume' });
  const [downloading, setDownloading] = useState(false);
  const [downloadError, setDownloadError] = useState(false);
  const query = useQuery({
    queryKey: ['resume-builder'],
    queryFn: buildResume,
    staleTime: 0,
    refetchOnMount: 'always',
    refetchOnWindowFocus: true,
    refetchInterval: 30000,
  });
  const data = query.data;

  async function handleDownload() {
    setDownloadError(false);
    setDownloading(true);
    try {
      const refreshed = await query.refetch();
      const latest = refreshed.data;
      if (refreshed.isError || !latest?.profile) {
        setDownloadError(true);
        return;
      }
      const { downloadResumePdf } = await import('./resumePdfService');
      await downloadResumePdf(latest);
    } catch {
      setDownloadError(true);
    } finally {
      setDownloading(false);
    }
  }

  return (
    <section className="container section resume-page">
      <div className="resume-controls">
        <div>
          <p className="eyebrow">Curriculum vitae</p>
          <h1 className="display page-title">Résumé</h1>
        </div>
        <button
          className="button button--primary"
          disabled={!data?.profile || query.isFetching || downloading}
          onClick={() => void handleDownload()}
        >
          <Download size={16} aria-hidden="true" style={{ marginRight: '0.5rem' }} />
          {downloading ? 'Preparing PDF…' : 'Download PDF'}
        </button>
      </div>
      {downloadError && <p role="alert">Unable to generate PDF right now. Please try again.</p>}

      {query.isPending && <p role="status">Loading résumé…</p>}
      {query.isError && <p role="alert">Unable to load the résumé right now.</p>}

      {data?.profile && !query.isError && (
        <article className="ats-resume" aria-label="Generated résumé">
          <header className="ats-resume__header">
            <h2>{data.profile.full_name}</h2>
            {data.profile.headline && <p className="ats-resume__headline">{data.profile.headline}</p>}
          </header>
          <div className="ats-resume__columns">
          <aside className="ats-resume__sidebar" aria-label="Contact and skills">
            {(data.contact?.email || data.contact?.phone || data.contact?.location || data.social.some(x => x.url.startsWith('https://'))) && <section className="ats-resume__section"><h2>Contact</h2>
            {(data.contact?.email || data.contact?.phone || data.contact?.location) && (
              <p className="ats-resume__meta">
                {[data.contact?.email, data.contact?.phone, data.contact?.location].filter(Boolean).join('  •  ')}
              </p>
            )}
            {data.social.some((x) => x.url.startsWith('https://')) && (
              <p className="ats-resume__links">
                {data.social
                  .filter((x) => x.url.startsWith('https://'))
                  .map((x) => (
                    <span key={x.id}>
                      <strong>{x.label}:</strong> <a href={x.url} target="_blank" rel="noopener noreferrer">{x.url.replace(/^https:\/\//, '')}</a>
                    </span>
                  ))}
              </p>
            )}
            </section>}
          {data.skills.length > 0 && (
            <section className="ats-resume__section">
              <h2>Technical Skills</h2>
              <div className="ats-resume__skills">
                {[...new Set(data.skills.map((x) => x.category || 'Other skills'))].map((category) => (
                  <p key={category}>
                    <strong>{category}: </strong>
                    {data.skills
                      .filter((x) => (x.category || 'Other skills') === category)
                      .map((x) => `${x.name}${x.is_learning ? ' (learning)' : ''}`)
                      .join(', ')}
                  </p>
                ))}
              </div>
            </section>
          )}

          </aside>
          <div className="ats-resume__main">
          {data.profile.bio && (
            <section className="ats-resume__section">
              <h2>Professional Summary</h2>
              <p>{data.profile.bio}</p>
            </section>
          )}

          {data.experience.length > 0 && (
            <section className="ats-resume__section">
              <h2>Experience</h2>
              {data.experience.map((x) => (
                <div className="resume-entry" key={x.id}>
                  <div className="resume-entry__head">
                    <h3>{x.title}</h3>
                    {x.organisation && <span className="resume-entry__sub">{x.organisation}</span>}
                  </div>
                  {x.description && <p>{x.description}</p>}
                </div>
              ))}
            </section>
          )}

          {data.education.length > 0 && (
            <section className="ats-resume__section">
              <h2>Education</h2>
              {data.education.map((x) => (
                <div className="resume-entry" key={x.id}>
                  <div className="resume-entry__head">
                    <h3>{x.qualification}</h3>
                    {x.institution && <span className="resume-entry__sub">{x.institution}</span>}
                  </div>
                  {x.description && <p>{x.description}</p>}
                </div>
              ))}
            </section>
          )}

          {data.projects.length > 0 && (
            <section className="ats-resume__section">
              <h2>Projects</h2>
              {data.projects.map((x) => (
                <div className="resume-entry" key={x.id}>
                  <div className="resume-entry__head">
                    <h3>{x.title}</h3>
                    {x.project_type && <span className="resume-entry__sub">{x.project_type}</span>}
                  </div>
                  {x.short_description && <p>{x.short_description}</p>}
                  {data.relations.technologies[x.id]?.length > 0 && (
                    <p className="resume-entry__tech">
                      <strong>Stack:</strong> {data.relations.technologies[x.id].join(' · ')}
                    </p>
                  )}
                  {x.contributions && <p>{x.contributions}</p>}
                  {data.relations.features[x.id]?.length > 0 && (
                    <ul>
                      {data.relations.features[x.id].map((feature, i) => <li key={i}>{feature}</li>)}
                    </ul>
                  )}
                  {x.repository_url?.startsWith('https://') && (
                    <p className="resume-entry__repo">
                      <a href={x.repository_url} target="_blank" rel="noopener noreferrer">{x.repository_url}</a>
                    </p>
                  )}
                </div>
              ))}
            </section>
          )}

          {data.achievements.length > 0 && (
            <section className="ats-resume__section">
              <h2>Certifications &amp; Achievements</h2>
              {data.achievements.map((x) => (
                <div className="resume-entry" key={x.id}>
                  <div className="resume-entry__head">
                    <h3>{x.title}</h3>
                    {x.earned_date && <span className="resume-entry__sub">{x.earned_date.slice(0, 10)}</span>}
                  </div>
                  {x.issuer && <p className="resume-entry__issuer">{x.issuer}</p>}
                  {x.description && <p>{x.description}</p>}
                </div>
              ))}
            </section>
          )}
          </div>
          </div>
        </article>
      )}
      {data && !data.profile && <p>No published profile is available to view a résumé.</p>}
    </section>
  );
}
