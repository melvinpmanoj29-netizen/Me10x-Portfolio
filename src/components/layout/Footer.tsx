import { useQuery } from '@tanstack/react-query';
import { socialLinks } from '../../features/portfolio/contactService';
import { PlatformIcon } from '../../features/portfolio/ContactDetails';
import { useHiddenAdminAccess } from '../../features/auth/useHiddenAdminAccess';

export function Footer() {
  const { activate } = useHiddenAdminAccess();
  const links = useQuery({ queryKey: ['social-links'], queryFn: socialLinks });
  return (
    <footer className="footer">
      <div className="container">
        <button className="footer__brand" onClick={activate}>© {new Date().getFullYear()} ME10X</button>
        <span>Engineering with purpose. Designing with precision.</span>
        <nav className="footer__links" aria-label="Social links">
          {links.data
            ?.filter((link) => link.show_footer && link.url.startsWith('https://'))
            .map((link) => (
              <a key={link.id} className="footer__link" href={link.url} target="_blank" rel="noopener noreferrer">
                <PlatformIcon platform={link.platform} url={link.url} />
                <span>{link.label}</span>
              </a>
            ))}
        </nav>
      </div>
    </footer>
  );
}
