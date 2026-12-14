import { useQuery } from '@tanstack/react-query';
import { socialLinks } from '../../features/portfolio/contactService';
import { SocialItem } from '../../features/portfolio/ContactDetails';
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
            ?.filter((link) => link.show_footer)
            .map((link) => (
              <SocialItem key={link.id} link={link} footer />
            ))}
        </nav>
      </div>
    </footer>
  );
}
