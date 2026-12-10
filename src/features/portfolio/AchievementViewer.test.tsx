import { fireEvent, render, screen, cleanup } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { AchievementViewer } from './AchievementViewer';
afterEach(cleanup);
test('shows available certificate details and supports zoom and close', () => {
  HTMLDialogElement.prototype.showModal = function () { this.setAttribute('open', ''); };
  HTMLDialogElement.prototype.close = vi.fn();
  const close = vi.fn();
  render(<AchievementViewer item={{ id: 'one', title: 'Certificate', description: 'Approved description', media_id: 'image', media_alt: 'Certificate scan' }} onClose={close} />);
  expect(screen.getByText('Approved description')).toBeInTheDocument();
  expect(screen.getByAltText('Certificate scan')).toHaveAttribute('src', '/api/media/image');
  fireEvent.click(screen.getByRole('button', { name: 'Enlarge image' }));
  expect(screen.getByRole('button', { name: 'Fit image' })).toHaveAttribute('aria-pressed', 'true');
  fireEvent.click(screen.getByRole('button', { name: 'Close achievement details' }));
  expect(close).toHaveBeenCalledOnce();
});
