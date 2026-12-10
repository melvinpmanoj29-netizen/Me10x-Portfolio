import { motion, useReducedMotion } from 'framer-motion';
import { useState } from 'react';
import { Button } from '../../components/ui/Button';
import type { Profile } from './homeService';

function HeroHexPattern() {
  const cells = [
    [55, 45], [145, 45], [235, 45],
    [10, 122], [100, 122], [190, 122], [280, 122],
    [55, 199], [145, 199], [235, 199],
    [10, 276], [100, 276], [190, 276], [280, 276],
    [55, 353], [145, 353], [235, 353],
  ];
  const hex = (cx: number, cy: number, r = 46) =>
    Array.from({ length: 6 }, (_, i) => {
      const a = (Math.PI / 180) * (60 * i - 30);
      return `${(cx + r * Math.cos(a)).toFixed(1)},${(cy + r * Math.sin(a)).toFixed(1)}`;
    }).join(' ');

  return (
    <svg className="hero__hex-svg" viewBox="0 0 330 410" fill="none" aria-hidden="true">
      {cells.map(([cx, cy], idx) => (
        <polygon key={idx} points={hex(cx, cy)} stroke="currentColor" strokeWidth="1" />
      ))}
    </svg>
  );
}

export function Hero({ profile }: { profile: Profile }) {
  const reducedMotion = useReducedMotion();
  const [failedImage, setFailedImage] = useState<string | null>(null);
  const api = import.meta.env.VITE_API_BASE_URL ?? '';
  const image = profile.portrait_visible
    ? profile.portrait_preview_url ?? (profile.portrait_media_id ? `${api}/api/media/${encodeURIComponent(profile.portrait_media_id)}` : null)
    : null;
  const x = Math.min(100, Math.max(0, Number(profile.portrait_position_x) || 0));
  const y = Math.min(100, Math.max(0, Number(profile.portrait_position_y) || 0));
  const layout = profile.portrait_layout === 'framed' ? 'framed' : 'editorial';

  return (
    <section className="hero" aria-labelledby="hero-title">
      <div className="container hero__inner">
        <motion.div
          className="hero__copy"
          initial={reducedMotion ? false : { opacity: 0, y: 14 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: reducedMotion ? 0 : 0.55 }}
        >
          <p className="hero__hello">Hello, I’m</p>
          <h1 id="hero-title" className="display">{profile.full_name}</h1>
          <p className="hero__title">{profile.headline}</p>
          <div className="hero__rule" />
          <p className="hero__tagline">{profile.tagline}</p>
          {profile.bio && <p className="muted hero__intro">{profile.bio}</p>}
          {profile.availability && <p className="hero__availability">{profile.availability}</p>}
          <div className="hero__actions">
            <Button to="/projects">Explore my work</Button>
            <Button variant="secondary" to="/resume">View résumé</Button>
          </div>
        </motion.div>

        <motion.div
          className={`hero__visual hero__visual--${layout}`}
          initial={reducedMotion ? false : { opacity: 0, y: 16 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: reducedMotion ? 0 : 0.7, delay: reducedMotion ? 0 : 0.1 }}
        >
          <div className="hero__geometry" aria-hidden="true">
            <HeroHexPattern />
          </div>
          {layout === 'framed' && <div className="hero__frame" aria-hidden="true" />}
          <div className="hero__image-wrap">
            {image && image !== failedImage ? (
              <img
                className="hero__portrait"
                src={image}
                alt={profile.portrait_alt || `Portrait of ${profile.full_name}`}
                style={{ objectPosition: `${x}% ${y}%` }}
                onError={() => setFailedImage(image)}
                fetchPriority="high"
              />
            ) : (
              <div className="hero__monogram" aria-label={`${profile.brand_name} monogram`}>
                <span>{profile.brand_name}</span>
              </div>
            )}
          </div>
        </motion.div>
      </div>
    </section>
  );
}
