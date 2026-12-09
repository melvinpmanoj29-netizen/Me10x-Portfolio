import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { CloudUpload, Database } from 'lucide-react';
import { useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import {
  achievements, adminProjects, createSkill, educationItems, experiences, logout, mediaItems, skills, upload,
} from './adminService';
import { SkillEditor } from './SkillEditor';
import { MediaList } from './MediaList';
import { PortraitEditor } from './PortraitEditor';
import { ResumeEditor } from './ResumeEditor';
import { GalleryEditor } from './GalleryEditor';
import { ProjectSeoEditor } from './ProjectSeoEditor';
import { ProfileEditor } from './ProfileEditor';
import { ProjectsEditor } from './ProjectsEditor';
import { AchievementsEditor } from './AchievementsEditor';
import { ExperienceEditor } from './ExperienceEditor';
import { EducationEditor } from './EducationEditor';
import './admin.css';

type SectionKey =
  | 'dashboard'
  | 'profile'
  | 'projects'
  | 'skills'
  | 'achievements'
  | 'certificates'
  | 'experience'
  | 'resume'
  | 'media'
  | 'settings';

const navItems: { key: SectionKey; label: string }[] = [
  { key: 'dashboard', label: 'Dashboard' },
  { key: 'profile', label: 'Profile' },
  { key: 'projects', label: 'Projects' },
  { key: 'skills', label: 'Skills' },
  { key: 'achievements', label: 'Achievements' },
  { key: 'certificates', label: 'Certificates' },
  { key: 'experience', label: 'Experience & Education' },
  { key: 'resume', label: 'Résumé' },
  { key: 'media', label: 'Media Library' },
  { key: 'settings', label: 'Settings' },
];

export default function AdminPage() {
  const client = useQueryClient();
  const navigate = useNavigate();
  const fileInputRef = useRef<HTMLInputElement | null>(null);
  const [active, setActive] = useState<SectionKey>('dashboard');
  const [name, setName] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [alt, setAlt] = useState('');
  const [dragging, setDragging] = useState(false);

  const skillList = useQuery({ queryKey: ['admin-skills'], queryFn: skills, retry: false });
  const projectList = useQuery({ queryKey: ['admin-projects'], queryFn: adminProjects, retry: false });
  const mediaList = useQuery({ queryKey: ['admin-media'], queryFn: mediaItems, retry: false });
  const achievementList = useQuery({ queryKey: ['admin-achievements'], queryFn: achievements, retry: false });
  const experienceList = useQuery({ queryKey: ['admin-experiences'], queryFn: experiences, retry: false });
  const educationList = useQuery({ queryKey: ['admin-education'], queryFn: educationItems, retry: false });

  const create = useMutation({
    mutationFn: createSkill,
    onSuccess: async () => {
      setName('');
      await client.invalidateQueries({ queryKey: ['admin-skills'] });
    },
  });

  const media = useMutation({
    mutationFn: ({ selected, description }: { selected: File; description: string }) => upload(selected, description),
    onSuccess: async () => {
      setFile(null);
      setAlt('');
      if (fileInputRef.current) fileInputRef.current.value = '';
      await client.invalidateQueries({ queryKey: ['admin-media'] });
    },
  });

  async function signOut() {
    try {
      await logout();
      client.clear();
      navigate('/admin/login');
    } catch {
      /* Preserve session state if logout fails. */
    }
  }

  return (
    <div className="cms-shell">
      <header className="cms-topbar">
        <span className="cms-brand">ME10X / CMS</span>
        <div className="cms-topbar__actions">
          <span>Administrator</span>
          <button type="button" className="cms-topbar__signout" onClick={signOut}>Sign out</button>
        </div>
      </header>

      <div className="cms-layout">
        <aside className="cms-sidebar">
          <nav aria-label="CMS navigation">
            {navItems.map((item) => (
              <button
                key={item.key}
                type="button"
                className={active === item.key ? 'cms-nav-item cms-nav-item--active' : 'cms-nav-item'}
                onClick={() => setActive(item.key)}
              >
                {item.label}
              </button>
            ))}
          </nav>
        </aside>

        <main className="cms-main">
          {active === 'dashboard' && (
            <>
              <header className="cms-header">
                <h1>Administration</h1>
                <p>Overview of your portfolio content and SQL Server storage.</p>
              </header>
              <div className="cms-stats-grid">
                <button type="button" className="cms-stat-card" onClick={() => setActive('projects')}>
                  <span className="cms-stat-card__label">Projects</span>
                  <span className="cms-stat-card__value">{projectList.data?.length ?? '—'}</span>
                </button>
                <button type="button" className="cms-stat-card" onClick={() => setActive('skills')}>
                  <span className="cms-stat-card__label">Skills</span>
                  <span className="cms-stat-card__value">{skillList.data?.length ?? '—'}</span>
                </button>
                <button type="button" className="cms-stat-card" onClick={() => setActive('achievements')}>
                  <span className="cms-stat-card__label">Achievements</span>
                  <span className="cms-stat-card__value">{achievementList.data?.length ?? '—'}</span>
                </button>
                <button type="button" className="cms-stat-card" onClick={() => setActive('experience')}>
                  <span className="cms-stat-card__label">Experience &amp; Education</span>
                  <span className="cms-stat-card__value">
                    {experienceList.data && educationList.data
                      ? experienceList.data.length + educationList.data.length
                      : '—'}
                  </span>
                </button>
                <button type="button" className="cms-stat-card" onClick={() => setActive('media')}>
                  <span className="cms-stat-card__label">Media assets</span>
                  <span className="cms-stat-card__value">{mediaList.data?.length ?? '—'}</span>
                </button>
              </div>
              <div className="cms-card">
                <h2>Quick actions</h2>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: '0.75rem' }}>
                  <button type="button" className="button button--primary" onClick={() => setActive('media')}>Upload media</button>
                  <button type="button" className="button button--secondary" onClick={() => setActive('projects')}>Manage projects</button>
                  <button type="button" className="button button--secondary" onClick={() => setActive('profile')}>Edit profile</button>
                  <Link className="button button--secondary" to="/">View public portfolio ↗</Link>
                </div>
              </div>
              <p className="cms-storage-note"><Database size={16} aria-hidden="true" /> Microsoft SQL Server storage</p>
            </>
          )}

          {active === 'profile' && (
            <>
              <header className="cms-header">
                <h1>Profile</h1>
                <p>Update your public identity, biography, and hero portrait.</p>
              </header>
              <section className="cms-card">
                <h2>Profile information</h2>
                <ProfileEditor />
              </section>
              <section className="cms-card">
                <h2>Portrait</h2>
                <PortraitEditor />
              </section>
            </>
          )}

          {active === 'projects' && (
            <>
              <header className="cms-header">
                <h1>Projects</h1>
                <p>Create, edit, publish, and organize portfolio projects.</p>
              </header>
              <section className="cms-card">
                <h2>Project editor</h2>
                <ProjectsEditor />
              </section>
              <section className="cms-card">
                <h2>Project galleries</h2>
                <GalleryEditor />
              </section>
              <section className="cms-card">
                <h2>Project SEO</h2>
                <ProjectSeoEditor />
              </section>
            </>
          )}

          {active === 'skills' && (
            <>
              <header className="cms-header">
                <h1>Skills</h1>
                <p>Manage technical skills and learning topics.</p>
              </header>
              <section className="cms-card">
                <h2>Add skill</h2>
                <form className="contact-form" onSubmit={(event) => { event.preventDefault(); if (name.trim()) create.mutate(name); }}>
                  <label>New skill <input value={name} onChange={(event) => setName(event.target.value)} maxLength={200} required /></label>
                  <button className="button button--primary" disabled={create.isPending}>Save draft</button>
                  {create.isError && <p role="alert">Unable to save skill.</p>}
                </form>
              </section>
              {skillList.isPending && <p role="status">Loading skills…</p>}
              {skillList.isError && <p role="alert">Unable to load skills.</p>}
              <ul className="cms-list">{skillList.data?.map((item) => <SkillEditor key={item.id} skill={item} />)}</ul>
            </>
          )}

          {active === 'achievements' && (
            <>
              <header className="cms-header">
                <h1>Achievements</h1>
                <p>Add, publish, and update milestones and awards.</p>
              </header>
              <section className="cms-card">
                <AchievementsEditor />
              </section>
            </>
          )}

          {active === 'certificates' && (
            <>
              <header className="cms-header">
                <h1>Certificates</h1>
                <p>Manage certifications and upload certificate images for your portfolio.</p>
              </header>
              <section className="cms-card">
                <h2>Certifications list</h2>
                <AchievementsEditor certificateMode />
              </section>
            </>
          )}

          {active === 'experience' && (
            <>
              <header className="cms-header">
                <h1>Experience &amp; Education</h1>
                <p>Maintain career roles, internships, and academic qualifications.</p>
              </header>
              <section className="cms-card">
                <h2>Experience</h2>
                <ExperienceEditor />
              </section>
              <section className="cms-card">
                <h2>Education</h2>
                <EducationEditor />
              </section>
            </>
          )}

          {active === 'resume' && (
            <>
              <header className="cms-header">
                <h1>Résumé</h1>
                <p>Choose which published PDF is served on your résumé page.</p>
              </header>
              <section className="cms-card">
                <ResumeEditor />
              </section>
            </>
          )}

          {active === 'media' && (
            <>
              <header className="cms-header">
                <h1>Media Library</h1>
                <p>Manage your portfolio assets.</p>
              </header>
              <form
                onSubmit={(event) => {
                  event.preventDefault();
                  if (file) media.mutate({ selected: file, description: alt });
                }}
              >
                <div
                  className={dragging ? 'cms-dropzone cms-dropzone--active' : 'cms-dropzone'}
                  onClick={() => fileInputRef.current?.click()}
                  onDragOver={(e) => { e.preventDefault(); setDragging(true); }}
                  onDragLeave={() => setDragging(false)}
                  onDrop={(e) => {
                    e.preventDefault();
                    setDragging(false);
                    const dropped = e.dataTransfer.files?.[0];
                    if (dropped) setFile(dropped);
                  }}
                >
                  <CloudUpload size={32} className="cms-dropzone__icon" aria-hidden="true" />
                  <span className="cms-dropzone__title">{file ? file.name : 'Upload files'}</span>
                  <span className="cms-dropzone__hint">Images and PDF documents</span>
                </div>
                <div className="cms-dropzone__controls">
                  <label>
                    File
                    <input
                      ref={fileInputRef}
                      type="file"
                      accept="image/png,image/jpeg,image/webp,application/pdf"
                      onChange={(event) => setFile(event.target.files?.[0] ?? null)}
                      required
                    />
                  </label>
                  <label>
                    Alt text
                    <input value={alt} onChange={(event) => setAlt(event.target.value)} maxLength={500} placeholder="Optional description" />
                  </label>
                  <button className="button button--primary" disabled={!file || media.isPending}>Upload draft</button>
                </div>
                {media.isError && <p role="alert">Unable to upload file.</p>}
                {media.isSuccess && <p role="status">Draft uploaded.</p>}
              </form>
              <MediaList />
              <p className="cms-storage-note"><Database size={16} aria-hidden="true" /> Microsoft SQL Server storage</p>
            </>
          )}

          {active === 'settings' && (
            <>
              <header className="cms-header">
                <h1>Settings</h1>
                <p>Environment and administrator session settings.</p>
              </header>
              <section className="cms-card">
                <h2>Workspace</h2>
                <p className="muted">Authenticated administrator session via HTTP-only cookies and CSRF protection.</p>
                <p className="cms-storage-note"><Database size={16} aria-hidden="true" /> Microsoft SQL Server storage (`ME10XPortfolioDB`)</p>
                <div style={{ display: 'flex', gap: '0.75rem', marginTop: '1rem', flexWrap: 'wrap' }}>
                  <Link className="button button--secondary" to="/">Return to portfolio</Link>
                  <button type="button" className="button button--primary" onClick={signOut}>Sign out</button>
                </div>
              </section>
            </>
          )}
        </main>
      </div>
    </div>
  );
}
