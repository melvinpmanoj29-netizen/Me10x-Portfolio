import { motion, useReducedMotion } from 'framer-motion';
import { useState } from 'react';
import { Button } from '../../components/ui/Button';
import type { Profile } from './homeService';

export function Hero({ profile }: { profile: Profile }) {
  const reducedMotion = useReducedMotion();
  const [failedImage, setFailedImage] = useState<string | null>(null);
  const api = import.meta.env.VITE_API_BASE_URL ?? '';
  const image = profile.portrait_visible ? profile.portrait_preview_url ?? (profile.portrait_media_id ? `${api}/api/media/${encodeURIComponent(profile.portrait_media_id)}` : null) : null;
  const x = Math.min(100, Math.max(0, Number(profile.portrait_position_x) || 0));
  const y = Math.min(100, Math.max(0, Number(profile.portrait_position_y) || 0));
  return <section className="hero" aria-labelledby="hero-title"><div className="container hero__inner"><motion.div className="hero__copy" initial={reducedMotion ? false : { opacity: 0, y: 14 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: reducedMotion ? 0 : .55 }}><p className="eyebrow hero__eyebrow">{profile.brand_name} <span aria-hidden="true">/</span> Portfolio</p><p className="hero__hello">Hello, I’m</p><h1 id="hero-title" className="display">{profile.full_name}</h1><p className="hero__title">{profile.headline}</p><div className="hero__rule" /><p className="hero__tagline">{profile.tagline}</p>{profile.bio && <p className="muted hero__intro">{profile.bio}</p>}{profile.availability && <p className="hero__availability">{profile.availability}</p>}<div className="hero__actions"><Button to="/projects">Explore my work</Button><Button variant="secondary" to="/resume">View résumé</Button></div></motion.div><motion.div className={`hero__visual hero__visual--${profile.portrait_layout === 'framed' ? 'framed' : 'editorial'}`} initial={reducedMotion ? false : { opacity: 0, y: 16 }} animate={{ opacity: 1, y: 0 }} transition={{ duration: reducedMotion ? 0 : .7, delay: reducedMotion ? 0 : .1 }}><div className="hero__geometry" aria-hidden="true" /><div className="hero__frame" aria-hidden="true" /><div className="hero__image-wrap">{image && image !== failedImage ? <img className="hero__portrait" src={image} alt={profile.portrait_alt || `Portrait of ${profile.full_name}`} style={{ objectPosition: `${x}% ${y}%` }} onError={() => setFailedImage(image)} fetchPriority="high" /> : <div className="hero__monogram" aria-label={`${profile.brand_name} monogram`}><span>{profile.brand_name}</span></div>}</div><p className="hero__visual-label" aria-hidden="true">THE PERSON BEHIND THE WORK <span>✦</span> {profile.brand_name}</p></motion.div></div></section>;
}
