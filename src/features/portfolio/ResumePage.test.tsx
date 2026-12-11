import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import ResumePage from './ResumePage';
import { buildResume, type ResumeData } from './resumeBuilderService';
import { downloadResumePdf } from './resumePdfService';

vi.mock('./resumeBuilderService', () => ({ buildResume: vi.fn() }));
vi.mock('./resumePdfService', () => ({ downloadResumePdf: vi.fn() }));

afterEach(() => {
  cleanup();
  vi.resetAllMocks();
});

const sampleData = (headline: string): ResumeData => ({
  profile: {
    full_name: 'Test Person',
    brand_name: 'Test',
    headline,
    bio: 'Published summary',
    tagline: null,
    availability: null,
    portrait_media_id: null,
    portrait_alt: null,
    portrait_visible: false,
    portrait_position_x: 50,
    portrait_position_y: 50,
    portrait_layout: 'editorial',
  },
  skills: [{ id: 'skill', name: 'TypeScript', category: 'Languages' }],
  experience: [],
  education: [],
  achievements: [],
  projects: [],
  relations: { technologies: {}, features: {}, media: {} },
  contact: undefined,
  social: [],
});

test('builds a résumé from current API data and triggers direct PDF download with refreshed content', async () => {
  const initial = sampleData('Initial Developer');
  const updated = sampleData('Updated Staff Engineer');
  vi.mocked(buildResume).mockResolvedValueOnce(initial).mockResolvedValueOnce(updated);
  vi.mocked(downloadResumePdf).mockResolvedValue('test-person-resume.pdf');

  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><ResumePage /></QueryClientProvider>);

  expect(await screen.findByRole('article', { name: 'Generated résumé' })).toBeInTheDocument();
  expect(screen.getByText('Test Person')).toBeInTheDocument();
  expect(screen.getByText('TypeScript')).toBeInTheDocument();

  const downloadButton = screen.getByRole('button', { name: 'Download PDF' });
  expect(downloadButton).toBeEnabled();
  fireEvent.click(downloadButton);

  await waitFor(() => expect(downloadResumePdf).toHaveBeenCalledWith(updated));
});

test('does not invent a résumé when the API fails', async () => {
  vi.mocked(buildResume).mockRejectedValue(new Error('offline'));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><ResumePage /></QueryClientProvider>);
  expect(await screen.findByRole('alert')).toHaveTextContent('Unable to load');
  expect(screen.queryByRole('article')).not.toBeInTheDocument();
});

test('does not download cached content after a refresh failure', async () => {
  vi.mocked(buildResume).mockResolvedValueOnce(sampleData('Original')).mockRejectedValue(new Error('offline'));
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><ResumePage /></QueryClientProvider>);
  await screen.findByRole('article');
  fireEvent.click(screen.getByRole('button', { name: 'Download PDF' }));
  await waitFor(() => expect(screen.getAllByRole('alert').some(x => x.textContent?.includes('Unable to generate PDF'))).toBe(true));
  expect(downloadResumePdf).not.toHaveBeenCalled();
});
