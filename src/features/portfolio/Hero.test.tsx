import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, test } from 'vitest';
import { Hero } from './Hero';
import type { Profile } from './homeService';

const profile: Profile = { full_name: 'Melvin P Manoj', brand_name: 'ME10X', headline: 'Full Stack Developer', tagline: 'Engineering with purpose.', bio: null, availability: null, portrait_media_id: '123', portrait_alt: 'Portrait of Melvin', portrait_visible: true, portrait_position_x: 30, portrait_position_y: 40, portrait_layout: 'editorial' };
afterEach(cleanup);
test('renders the configured portrait with descriptive text and focal position', () => {
  render(<MemoryRouter><Hero profile={profile} /></MemoryRouter>);
  expect(screen.getByRole('img', { name: 'Portrait of Melvin' })).toHaveStyle({ objectPosition: '30% 40%' });
});
test('uses the monogram when the portrait is hidden or fails', () => {
  const { rerender } = render(<MemoryRouter><Hero profile={{ ...profile, portrait_visible: false }} /></MemoryRouter>);
  expect(screen.getByLabelText('ME10X monogram')).toBeInTheDocument();
  rerender(<MemoryRouter><Hero profile={profile} /></MemoryRouter>);
  fireEvent.error(screen.getByRole('img', { name: 'Portrait of Melvin' }));
  expect(screen.getByLabelText('ME10X monogram')).toBeInTheDocument();
});
