import { afterEach, expect, test, vi } from 'vitest';
import { getProjectRelations } from './projectService';

afterEach(() => vi.unstubAllGlobals());
test('maps project media returned by the API to accessible image URLs', async () => {
  const mock = vi.fn(async (url: string) => ({ ok: true, json: async () => url.endsWith('project-media') ? [{ project_id: 'project-a', media_id: 'image-a', alt_text: 'Project screenshot' }] : [] }));
  vi.stubGlobal('fetch', mock);
  const result = await getProjectRelations();
  expect(result.media['project-a']).toEqual([{ url: '/api/media/image-a', alt: 'Project screenshot' }]);
});
test('reports errors instead of showing a partial gallery as complete', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: false }));
  await expect(getProjectRelations()).rejects.toThrow('Content unavailable');
});
