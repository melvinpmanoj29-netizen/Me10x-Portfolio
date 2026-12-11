import fs from 'node:fs';
import path from 'node:path';
import { defineConfig, loadEnv, type Plugin } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

import { isAdminApiRoutePath, isAdminRoutePath } from './src/features/auth/adminPath';

async function hasVerifiedAdminSession(apiTarget: string, cookieHeader?: string): Promise<boolean> {
  try {
    const verify = await fetch(`${apiTarget}/api/auth/session`, {
      headers: cookieHeader ? { cookie: cookieHeader } : {},
    });
    if (!verify.ok || !(verify.headers.get('content-type') ?? '').includes('application/json')) {
      return false;
    }
    const body = (await verify.json()) as { authenticated?: unknown };
    return body?.authenticated === true;
  } catch {
    return false;
  }
}

function createAdminGuardMiddleware(
  apiTarget: string,
  renderNotFound: (url: string) => Promise<string>,
) {
  return async (
    req: { method?: string; url?: string; headers: { cookie?: string } },
    res: { statusCode: number; setHeader: (name: string, value: string) => void; end: (chunk?: string) => void },
    next: () => void,
  ) => {
    const method = (req.method ?? 'GET').toUpperCase();
    const rawUrl = req.url ?? '/';
    const urlPath = rawUrl.split(/[?#]/, 1)[0] ?? '/';
    if (isAdminApiRoutePath(rawUrl) && urlPath !== '/api/admin' && !urlPath.startsWith('/api/admin/')) {
      res.setHeader('Cache-Control', 'no-store');
      const authorized = await hasVerifiedAdminSession(apiTarget, req.headers.cookie);
      res.statusCode = authorized ? 404 : 401;
      res.end();
      return;
    }
    if ((method === 'GET' || method === 'HEAD') && isAdminRoutePath(rawUrl)) {
      res.setHeader('X-Robots-Tag', 'noindex, nofollow');
      res.setHeader('Cache-Control', 'no-store');
      if (!(await hasVerifiedAdminSession(apiTarget, req.headers.cookie))) {
        res.statusCode = 404;
        res.setHeader('Content-Type', 'text/html; charset=utf-8');
        res.end(method === 'HEAD' ? undefined : await renderNotFound(rawUrl));
        return;
      }
    }
    next();
  };
}

function adminServerValidation(apiTarget: string): Plugin {
  return {
    name: 'me10x-admin-server-validation',
    configureServer(server) {
      server.middlewares.use(
        createAdminGuardMiddleware(apiTarget, async (url) => {
          const rawHtml = fs.readFileSync(path.resolve(process.cwd(), 'index.html'), 'utf8');
          return server.transformIndexHtml(url, rawHtml);
        }),
      );
    },
    configurePreviewServer(server) {
      server.middlewares.use(
        createAdminGuardMiddleware(apiTarget, async () => {
          const distHtml = path.resolve(process.cwd(), 'dist', 'index.html');
          if (fs.existsSync(distHtml)) {
            return fs.readFileSync(distHtml, 'utf8');
          }
          return '<!doctype html><html><head><title>Page not found | ME10X</title><meta name="robots" content="noindex, nofollow"></head><body><main><h1>Page not found</h1><a href="/">Back to portfolio</a></main></body></html>';
        }),
      );
    },
  };
}

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), 'VITE_');
  const apiTarget = process.env.VITE_DEV_API_TARGET || env.VITE_DEV_API_TARGET || 'http://localhost:5080';
  return {
    plugins: [react(), tailwindcss(), adminServerValidation(apiTarget)],
    server: {
      watch: { ignored: ['**/server/**/bin/**', '**/server/**/obj/**', '**/artifacts/**', '**/test-results/**'] },
      proxy: { '/api': { target: apiTarget, changeOrigin: true } },
    },
    preview: {
      proxy: { '/api': { target: apiTarget, changeOrigin: true } },
    },
  };
});
