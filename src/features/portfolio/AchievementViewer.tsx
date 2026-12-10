import { useEffect, useRef, useState } from 'react';
import type { PublicItem } from './publicService';

export function AchievementViewer({ item, onClose }: { item: PublicItem; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [zoomed, setZoomed] = useState(false);
  useEffect(() => {
    const element = dialog.current;
    const previous = document.activeElement as HTMLElement | null;
    element?.showModal();
    return () => { element?.close(); previous?.focus(); };
  }, []);
  const image = item.media_id ? `${import.meta.env.VITE_API_BASE_URL ?? ''}/api/media/${encodeURIComponent(item.media_id)}` : null;
  return <dialog className="achievement-viewer" ref={dialog} aria-labelledby="achievement-title" onCancel={onClose} onClick={(event) => { if (event.target === event.currentTarget) onClose(); }}><div className="achievement-viewer__header"><h2 id="achievement-title">{item.title}</h2><button type="button" onClick={onClose} aria-label="Close achievement details">×</button></div>{image && <><div className={`achievement-viewer__image ${zoomed ? 'is-zoomed' : ''}`}><img src={image} alt={item.media_alt || item.title || 'Certificate'} /></div><button className="button button--secondary" type="button" aria-pressed={zoomed} onClick={() => setZoomed(!zoomed)}>{zoomed ? 'Fit image' : 'Enlarge image'}</button><button className="button button--secondary" type="button" onClick={()=>{void dialog.current?.querySelector('img')?.requestFullscreen?.().catch(()=>{});}}>Fullscreen image</button></>}{item.issuer && <p className="public-card__detail">{item.issuer}</p>}{item.kind && <p>{item.kind}</p>}{item.earned_date&&<p>Earned {item.earned_date.slice(0,10)}</p>}{item.expiration_date&&<p>Expires {item.expiration_date.slice(0,10)}</p>}{item.credential_id&&<p>Credential: {item.credential_id}</p>}{item.detail&&<p className="muted">{item.detail}</p>}{item.outcomes&&<section><h3>Learning outcomes</h3><ul>{item.outcomes.split('\n').filter(Boolean).map((line,i)=><li key={i}>{line}</li>)}</ul></section>}{item.associated_skills&&<p>{item.associated_skills.split('\n').join(' · ')}</p>}{item.verification_url?.startsWith('https://')&&<a className="button button--secondary" href={item.verification_url} target="_blank" rel="noopener noreferrer">Verify credential</a>}{item.pdf_id&&<a className="button button--secondary" href={`${import.meta.env.VITE_API_BASE_URL??''}/api/media/${encodeURIComponent(item.pdf_id)}`} target="_blank" rel="noopener noreferrer">Download original PDF</a>}{item.organisation && <p className="public-card__detail">{item.organisation}</p>}{item.description && <p className="muted">{item.description}</p>}</dialog>;
}
