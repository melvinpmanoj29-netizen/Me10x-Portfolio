import { cleanup, render, waitFor } from '@testing-library/react';
import { afterEach, expect, test } from 'vitest';
import { usePageSeo } from './usePageSeo';

function TestPage({ noindex }: { noindex: boolean }) { usePageSeo({ title: 'Project | ME10X', description: 'Project summary', path: '/projects/example', noindex, structured: noindex ? undefined : { '@type': 'CreativeWork', name: '<example>' } }); return null; }
afterEach(() => { cleanup(); document.head.querySelector('#page-structured-data')?.remove(); });
test('updates canonical, social metadata, robots and structured data across routes', async () => {
  const { rerender } = render(<TestPage noindex={false} />);
  await waitFor(() => expect(document.title).toBe('Project | ME10X'));
  expect(document.querySelector('link[rel="canonical"]')?.getAttribute('href')).toContain('/projects/example');
  expect(document.querySelector('meta[property="og:title"]')?.getAttribute('content')).toBe('Project | ME10X');
  expect(document.querySelector('meta[name="robots"]')?.getAttribute('content')).toBe('index, follow');
  expect(document.getElementById('page-structured-data')?.textContent).not.toContain('<example>');
  rerender(<TestPage noindex />);
  await waitFor(() => expect(document.querySelector('meta[name="robots"]')?.getAttribute('content')).toBe('noindex, nofollow'));
  expect(document.getElementById('page-structured-data')).toBeNull();
});
