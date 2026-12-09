import { createClient } from 'https://esm.sh/@supabase/supabase-js@2';

Deno.serve(async (request) => {
  const origin = Deno.env.get('SITE_ORIGIN');
  const cors = { 'Access-Control-Allow-Origin': origin ?? '', 'Access-Control-Allow-Headers': 'authorization, apikey, content-type, x-client-info', 'Access-Control-Allow-Methods': 'POST, OPTIONS', Vary: 'Origin' };
  if (!origin || request.headers.get('origin') !== origin) return new Response('Forbidden', { status: 403 });
  if (request.method === 'OPTIONS') return new Response(null, { headers: cors });
  if (request.method !== 'POST') return new Response('Method not allowed', { status: 405, headers: cors });
  try {
    if (Number(request.headers.get('content-length') ?? 0) > 12000) throw new Error();
    const raw = await request.text();
    if (new TextEncoder().encode(raw).length > 12000) throw new Error();
    const body = JSON.parse(raw);
    if (typeof body.token !== 'string' || body.token.length > 2048 || typeof body.name !== 'string' || typeof body.email !== 'string' || typeof body.description !== 'string') throw new Error();
    const secret = Deno.env.get('TURNSTILE_SECRET_KEY');
    if (!secret) throw new Error();
    const verification = await fetch('https://challenges.cloudflare.com/turnstile/v0/siteverify', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ secret, response: body.token }) });
    const result = await verification.json();
    if (!result.success || result.hostname !== new URL(origin).hostname) throw new Error();
    const client = createClient(Deno.env.get('SUPABASE_URL')!, Deno.env.get('SUPABASE_SERVICE_ROLE_KEY')!);
    const { error } = await client.rpc('submit_contact', { p_name: body.name, p_email: body.email, p_service: typeof body.service === 'string' ? body.service : '', p_description: body.description, p_budget: typeof body.budget === 'string' ? body.budget : '', p_deadline: body.deadline || null });
    if (error) throw error;
    return Response.json({ success: true }, { headers: cors });
  } catch { return Response.json({ error: 'Unable to submit your enquiry. Please try again later.' }, { status: 400, headers: cors }); }
});
