import { useHiddenAdminAccess } from '../../features/auth/useHiddenAdminAccess';
export function Footer() { const { activate } = useHiddenAdminAccess(); return <footer className="footer"><div className="container"><button className="footer__brand" onClick={activate}>© {new Date().getFullYear()} ME10X</button><span>Engineering with purpose. Designing with precision.</span></div></footer>; }
