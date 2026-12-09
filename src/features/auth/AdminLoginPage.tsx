import { Link } from 'react-router-dom';
import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useQueryClient } from '@tanstack/react-query';
import { Eye, EyeOff, LockKeyhole } from 'lucide-react';
import { login } from '../admin/adminService';
import { usePageSeo } from '../../lib/usePageSeo';
export default function AdminLoginPage() {
  usePageSeo({ title: 'Sign in | ME10X', description: 'Private administration.', path: '/admin/login', noindex: true });
  const [email, setEmail] = useState(''); const [password, setPassword] = useState(''); const [code, setCode] = useState('');
  const [busy, setBusy] = useState(false); const [error, setError] = useState(false); const [visible, setVisible] = useState(false);
  const navigate = useNavigate(); const client = useQueryClient();
  async function submit(event: React.FormEvent<HTMLFormElement>) { event.preventDefault(); setError(false); setBusy(true); try { await login(email, password, code); setPassword(''); setCode(''); await client.invalidateQueries({ queryKey: ['admin-session'] }); navigate('/admin', { replace: true }); } catch { setPassword(''); setCode(''); setError(true); } finally { setBusy(false); } }
  return <main className="auth-page"><div className="auth-card"><Link className="auth-brand" to="/">ME10X <span>✦</span></Link><div className="auth-icon"><LockKeyhole size={20} aria-hidden="true" /></div><p className="eyebrow">Private access</p><h1 className="display">Administrator sign in</h1><p className="muted">Sign in to manage your portfolio.</p><form className="contact-form auth-form" onSubmit={submit}><label>Email<input type="email" autoComplete="username" value={email} onChange={(event) => setEmail(event.target.value)} maxLength={254} required /></label><label>Password<span className="password-field"><input type={visible ? 'text' : 'password'} autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} maxLength={1024} required /><button type="button" aria-label={visible ? 'Hide password' : 'Show password'} aria-pressed={visible} onClick={() => setVisible(!visible)}>{visible ? <EyeOff size={19} /> : <Eye size={19} />}</button></span></label><label>Authentication code<input inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{6}" maxLength={6} value={code} onChange={(event) => setCode(event.target.value)} required /></label><button className="button button--primary" disabled={busy}>{busy ? 'Signing in…' : 'Sign in'}</button>{error && <p role="alert">Unable to sign in. Check your details or try again later.</p>}</form><Link className="auth-return" to="/">← Return to portfolio</Link></div></main>;
}
