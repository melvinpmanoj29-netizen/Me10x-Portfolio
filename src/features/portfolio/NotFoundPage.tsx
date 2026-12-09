import { Button } from '../../components/ui/Button';
import { usePageSeo } from '../../lib/usePageSeo';
export default function NotFoundPage() { usePageSeo({ title: 'Page not found | ME10X', description: 'Page not found.', path: '/', noindex: true }); return <main className="container section"><p className="eyebrow">404</p><h1 className="display">Page not found</h1><Button to="/">Back to portfolio</Button></main>; }
