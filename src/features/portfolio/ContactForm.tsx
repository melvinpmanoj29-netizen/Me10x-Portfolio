import { useEffect, useRef, useState } from 'react';

declare global { interface Window { turnstile?: { render: (element: HTMLElement, options: { sitekey: string; callback: (token: string) => void; 'expired-callback': () => void }) => string; remove: (id: string) => void; reset: (id: string) => void }; } }
export function ContactForm() {
  const target = useRef<HTMLDivElement>(null);
  const widgetRef = useRef<string | undefined>(undefined);
  const [token, setToken] = useState('');
  const [status, setStatus] = useState<'idle' | 'sending' | 'success' | 'error'>('idle');
  const sitekey = import.meta.env.VITE_TURNSTILE_SITE_KEY;
  useEffect(() => {
    if (!sitekey || !target.current) return;
    let widget: string | undefined;
    const script = document.createElement('script');
    script.src = 'https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit';
    script.async = true;
    script.onload = () => { if (target.current && window.turnstile) { widget = window.turnstile.render(target.current, { sitekey, callback: setToken, 'expired-callback': () => setToken('') }); widgetRef.current = widget; } };
    document.head.appendChild(script);
    return () => { if (widget) window.turnstile?.remove(widget); script.remove(); };
  }, [sitekey]);
  async function submit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault(); if (!token) return;
    const form = event.currentTarget; const fields = new FormData(form);
    setStatus('sending');
    try { const response = await fetch(`${import.meta.env.VITE_API_BASE_URL ?? ''}/api/contact`, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ name: fields.get('name'), email: fields.get('email'), service: fields.get('service'), description: fields.get('description'), budget: fields.get('budget'), deadline: fields.get('deadline') || null, token }) }); setStatus(response.ok ? 'success' : 'error'); if (response.ok) form.reset(); } catch { setStatus('error'); } finally { setToken(''); if (widgetRef.current) window.turnstile?.reset(widgetRef.current); }
  }
  return <section className="container section" id="contact"><header className="public-heading"><p className="eyebrow">Let's work together</p><h2 className="display">Start a conversation</h2><p className="muted">Tell me about your project.</p></header><form onSubmit={submit} className="contact-form"><label>Name<input name="name" required maxLength={120} /></label><label>Email<input name="email" type="email" required maxLength={254} /></label><label>Service required<input name="service" maxLength={200} /></label><label>Project description<textarea name="description" required minLength={10} maxLength={5000} /></label><label>Budget (optional)<input name="budget" maxLength={100} /></label><label>Deadline (optional)<input name="deadline" type="date" /></label><div ref={target} /><button className="button button--primary" disabled={!token || status === 'sending'}>{status === 'sending' ? 'Sending…' : 'Send enquiry'}</button>{!sitekey && <p>Contact is temporarily unavailable.</p>}{status === 'success' && <p role="status">Your enquiry has been sent.</p>}{status === 'error' && <p role="alert">Unable to send your enquiry. Please try again later.</p>}</form></section>;
}
