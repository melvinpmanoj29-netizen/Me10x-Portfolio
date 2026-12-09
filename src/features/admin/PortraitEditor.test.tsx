import { cleanup, fireEvent, render, screen, waitFor } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import { PortraitEditor } from './PortraitEditor';
import { mediaItems, portraitSettings, savePortrait } from './adminService';

vi.mock('./adminService', () => ({
  mediaItems: vi.fn(), portraitSettings: vi.fn(), savePortrait: vi.fn(),
}));
afterEach(() => { cleanup(); vi.resetAllMocks(); });
test('edits portrait visibility, position and layout and saves through the service', async () => {
  vi.mocked(mediaItems).mockResolvedValue([{ id: 'image-id', name: 'portrait.jpg', mimeType: 'image/jpeg', altText: 'Portrait', status: 'published' }]);
  vi.mocked(portraitSettings).mockResolvedValue({ mediaId: 'image-id', alt: 'Portrait', visible: true, positionX: 50, positionY: 40, layout: 'editorial' });
  vi.mocked(savePortrait).mockResolvedValue();
  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(<QueryClientProvider client={client}><PortraitEditor /></QueryClientProvider>);
  fireEvent.click(await screen.findByLabelText('Show portrait'));
  fireEvent.change(screen.getByLabelText(/Horizontal position/), { target: { value: '25' } });
  fireEvent.change(screen.getByLabelText('Layout'), { target: { value: 'framed' } });
  fireEvent.click(screen.getByRole('button', { name: 'Save portrait settings' }));
  await waitFor(() => expect(savePortrait).toHaveBeenCalledWith(expect.objectContaining({ mediaId: 'image-id', visible: false, positionX: 25, layout: 'framed' }), expect.anything()));
});
