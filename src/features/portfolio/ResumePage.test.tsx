import { cleanup, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import ResumePage from './ResumePage';
import { resumeAvailability } from './resumeService';

vi.mock('./resumeService', () => ({ resumeAvailability: vi.fn(), resumeDownloadUrl: '/api/resume/download' }));
afterEach(() => { cleanup(); vi.resetAllMocks(); });
test('offers a download only when a published résumé exists', async () => {
  vi.mocked(resumeAvailability).mockResolvedValue(true);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><ResumePage /></QueryClientProvider>);
  expect(await screen.findByRole('link', { name: 'Download résumé' })).toHaveAttribute('href', '/api/resume/download');
});
test('shows an unavailable message when no résumé exists', async () => {
  vi.mocked(resumeAvailability).mockResolvedValue(false);
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><ResumePage /></QueryClientProvider>);
  expect(await screen.findByText('No résumé is currently available.')).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: 'Download résumé' })).not.toBeInTheDocument();
});
