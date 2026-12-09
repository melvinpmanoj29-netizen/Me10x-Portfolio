import { render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { expect, test, vi } from 'vitest';
import { AdminGuard } from './AdminGuard';
test('fails closed and redirects an unauthenticated visitor', async () => {
  vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new Error('offline')));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><MemoryRouter initialEntries={['/admin']}><Routes><Route path="/admin" element={<AdminGuard><p>Private</p></AdminGuard>} /><Route path="/admin/login" element={<p>Login</p>} /></Routes></MemoryRouter></QueryClientProvider>);
  expect(await screen.findByText('Login')).toBeInTheDocument();
  vi.unstubAllGlobals();
});
