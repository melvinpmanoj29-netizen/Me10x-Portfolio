import { socialKind } from './socialDestination';
import type { SocialLink } from './contactService';
import { useQuery } from '@tanstack/react-query';
import { ArrowUpRight, Clock, Github, Globe, Linkedin, Mail, MapPin, Phone } from 'lucide-react';
import { useState } from 'react';
import { contactInfo, socialIconUrl, socialLinks } from './contactService';
import { DiscordIcon } from './DiscordIcon';
import { resolvePlatformIcon } from './platformIconRegistry';

export function PlatformIcon({ platform, url }: { platform: string; url: string }) {
  const resolved = resolvePlatformIcon(platform, url);
  const source = resolved.assetUrl ?? socialIconUrl(resolved.slug, url);
  const [loadedSource, setLoadedSource] = useState<string | null>(null);
  const [failedSource, setFailedSource] = useState<string | null>(null);
  const normalized = resolved.slug;
  const kind = socialKind(platform);
  if (kind === 'email') return <Mail size={18} className="contact-social__fallback" aria-hidden="true" />;
  if (kind === 'phone') return <Phone size={18} className="contact-social__fallback" aria-hidden="true" />;
  if (normalized === 'discord') {
    return <DiscordIcon />;
  }
  // Render these brands with currentColor so contacts and footer use the same
  // theme token, independent of CDN colours or raster favicon fallbacks.
  if (normalized === 'github') {
    return <Github size={18} className="contact-social__fallback" aria-hidden="true" />;
  }
  if (normalized === 'linkedin') {
    return <Linkedin size={18} className="contact-social__fallback" aria-hidden="true" />;
  }
  if (failedSource === source || !resolved.slug) {
    return <Globe size={16} className="contact-social__fallback" aria-hidden="true" />;
  }
  return (
    <span className="contact-social__icon" aria-hidden="true">
      {loadedSource === source
        ? <span className="contact-social__mask" style={{ maskImage: `url("${source}")`, WebkitMaskImage: `url("${source}")` }} />
        : <Globe size={18} className="contact-social__fallback" />}
      <img src={source} alt="" className="contact-social__loader"
        onLoad={() => setLoadedSource(source)} onError={() => setFailedSource(source)} />
    </span>
  );
}

export function SocialItem({ link, footer = false }: { link: SocialLink; footer?: boolean }) {
  const className = footer ? 'footer__link' : 'contact-social__link';
  const content = <>
    <PlatformIcon platform={link.platform} url={link.url} />
    <span className={footer ? undefined : 'contact-social__label'}>{link.label}</span>
  </>;
  if (!link.url) return <span className={className}>{content}</span>;
  return <a className={className} href={link.url} target={link.url.startsWith('https:') ? '_blank' : undefined} rel="noopener noreferrer">
    {content}
    {!footer && <ArrowUpRight size={15} className="contact-social__arrow" aria-hidden="true" />}
  </a>;
}

export function ContactDetails() {
  const info = useQuery({ queryKey: ['contact-info'], queryFn: contactInfo });
  const links = useQuery({ queryKey: ['social-links'], queryFn: socialLinks });
  const item = info.data?.[0];
  const validLinks = links.data ?? [];

  return (
    <aside className="contact-details">
      <h3>Get in touch</h3>
      {info.isError && <p>Contact details are unavailable.</p>}
      <div className="contact-details__list">
        {item?.email && (
          <a className="contact-details__link" href={`mailto:${item.email}`}>
            <Mail size={16} aria-hidden="true" />
            <span>{item.email}</span>
          </a>
        )}
        {item?.phone && (
          <a className="contact-details__link" href={`tel:${item.phone.replace(/[^+0-9]/g, '')}`}>
            <Phone size={16} aria-hidden="true" />
            <span>{item.phone}</span>
          </a>
        )}
        {item?.whatsapp && (
          <a
            className="contact-details__link"
            href={`https://wa.me/${item.whatsapp.replace(/\D/g, '')}`}
            target="_blank"
            rel="noreferrer"
          >
            <PlatformIcon platform="WhatsApp" url="https://wa.me/" />
            <span>WhatsApp</span>
            <ArrowUpRight size={14} className="contact-details__arrow" aria-hidden="true" />
          </a>
        )}
        {item?.location && (
          <p className="contact-details__meta">
            <MapPin size={16} aria-hidden="true" />
            <span>{item.location}</span>
          </p>
        )}
        {item?.availability && (
          <p className="contact-details__meta">
            <Clock size={16} aria-hidden="true" />
            <span>{item.availability}</span>
          </p>
        )}
      </div>

      {validLinks.length > 0 && (
        <>
          <h3>Find me online</h3>
          <ul className="contact-social__list">
            {validLinks.map((link) => (
              <li key={link.id}>
                <SocialItem link={link} />
              </li>
            ))}
          </ul>
        </>
      )}
    </aside>
  );
}
