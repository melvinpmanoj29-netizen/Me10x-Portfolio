import { useEffect } from 'react';

interface Seo { title: string; description: string; path: string; type?: 'website' | 'article'; structured?: Record<string, string>; noindex?: boolean }
export function usePageSeo({ title, description, path, type = 'website', structured, noindex = false }: Seo) {
  const structuredJson = structured ? JSON.stringify(structured).replace(/</g, '\\u003c') : '';
  useEffect(() => {
    document.title = title;
    const base = import.meta.env.VITE_SITE_URL || window.location.origin;
    let canonical: string;
    try { const root = new URL(base); if (!['http:', 'https:'].includes(root.protocol)) throw new Error('Invalid site URL'); canonical = new URL(path, root.origin).href; } catch { canonical = new URL(path, window.location.origin).href; }
    function meta(selector: string, attrs: Record<string, string>, content: string) { let element = document.head.querySelector<HTMLMetaElement>(selector); if (!element) { element = document.createElement('meta'); Object.entries(attrs).forEach(([key, value]) => element!.setAttribute(key, value)); document.head.appendChild(element); } element.content = content; }
    meta('meta[name="description"]', { name: 'description' }, description);
    meta('meta[name="robots"]', { name: 'robots' }, noindex ? 'noindex, nofollow' : 'index, follow');
    meta('meta[property="og:title"]', { property: 'og:title' }, title);
    meta('meta[property="og:description"]', { property: 'og:description' }, description);
    meta('meta[property="og:type"]', { property: 'og:type' }, type);
    meta('meta[property="og:url"]', { property: 'og:url' }, canonical);
    meta('meta[name="twitter:card"]', { name: 'twitter:card' }, 'summary');
    meta('meta[name="twitter:title"]', { name: 'twitter:title' }, title);
    meta('meta[name="twitter:description"]', { name: 'twitter:description' }, description);
    let link = document.head.querySelector<HTMLLinkElement>('link[rel="canonical"]'); if (!link) { link = document.createElement('link'); link.rel = 'canonical'; document.head.appendChild(link); } link.href = canonical;
    let script = document.getElementById('page-structured-data') as HTMLScriptElement | null;
    if (structuredJson) { if (!script) { script = document.createElement('script'); script.id = 'page-structured-data'; script.type = 'application/ld+json'; document.head.appendChild(script); } script.textContent = structuredJson; } else script?.remove();
  }, [title, description, path, type, structuredJson, noindex]);
}
