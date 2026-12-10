import { render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { expect, test, vi } from 'vitest';
import { AdminGuard } from './AdminGuard';

test('fails closed with NotFoundPage for an unauthenticated visitor', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/admin']}>
        <Routes>
          <Route path="/admin" element={<AdminGuard><p>Private</p></AdminGuard>} />
          <Route path="/admin/login" element={<p>Login</p>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
  expect(await screen.findByRole('heading', { name: /page not found/i })).toBeInTheDocument();
  expect(screen.queryByText('Private')).not.toBeInTheDocument();
  expect(screen.queryByText('Login')).not.toBeInTheDocument();
  vi.unstubAllGlobals();
});

test('fails closed on uppercase /Admin route when session is denied', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ authenticated: false }), { status: 401 })));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={['/Admin/projects']}>
        <Routes>
          <Route path="/admin/*" element={<AdminGuard><p>Private CMS</p></AdminGuard>} />
        </Routes>
      </MemoryRouter>
    </QueryClientProvider>,
  );
  expect(await screen.findByRole('heading', { name: /page not found/i })).toBeInTheDocument();
  expect(screen.queryByText('Private CMS')).not.toBeInTheDocument();
  expect(document.title).not.toContain('Administration');
  vi.unstubAllGlobals();
});
