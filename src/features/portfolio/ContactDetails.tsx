import { useQuery } from '@tanstack/react-query';
import { ArrowUpRight, Clock, Globe, Mail, MapPin, MessageCircle, Phone } from 'lucide-react';
import { useState } from 'react';
import { contactInfo, socialIconUrl, socialLinks } from './contactService';

export function PlatformIcon({ platform, url }: { platform: string; url: string }) {
  const [failed, setFailed] = useState(false);
  if (failed || !platform.trim()) {
    return <Globe size={16} className="contact-social__fallback" aria-hidden="true" />;
  }
  return (
    <img
      src={socialIconUrl(platform, url)}
      alt=""
      aria-hidden="true"
      className="contact-social__icon"
      loading="lazy"
      onError={() => setFailed(true)}
    />
  );
}

export function ContactDetails() {
  const info = useQuery({ queryKey: ['contact-info'], queryFn: contactInfo });
  const links = useQuery({ queryKey: ['social-links'], queryFn: socialLinks });
  const item = info.data?.[0];
  const validLinks = (links.data ?? []).filter((link) => link.url.startsWith('https://'));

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
            <MessageCircle size={16} aria-hidden="true" />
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
                <a className="contact-social__link" href={link.url} target="_blank" rel="noopener noreferrer">
                  <PlatformIcon platform={link.platform} url={link.url} />
                  <span className="contact-social__label">{link.label}</span>
                  <ArrowUpRight size={15} className="contact-social__arrow" aria-hidden="true" />
                </a>
              </li>
            ))}
          </ul>
        </>
      )}
    </aside>
  );
}
