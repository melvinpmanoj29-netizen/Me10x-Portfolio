import { cleanup, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import { ContactDetails, PlatformIcon } from './ContactDetails';
import * as contactService from './contactService';

vi.mock('./contactService', async () => {
  const actual = await vi.importActual<typeof contactService>('./contactService');
  return {
    ...actual,
    contactInfo: vi.fn(),
    socialLinks: vi.fn(),
  };
});

afterEach(() => {
  cleanup();
  vi.resetAllMocks();
});

test.each(['https://discord.gg/invite', 'https://discord.com/users/123', 'https://www.discordapp.com/invite/test'])('recognises Discord URLs without a remote icon request: %s', url => {
  const { container } = render(<PlatformIcon platform="Community" url={url} />);
  expect(container.querySelector('svg[fill="currentColor"] path')).not.toBeNull();
  expect(container.querySelector('img')).toBeNull();
});

test('does not mistake a lookalike domain for Discord', () => {
  const { container } = render(<PlatformIcon platform="Community" url="https://notdiscord.com" />);
  expect(container.querySelector('img')).not.toBeNull();
});

test('renders known social brands using theme-coloured vectors', async () => {
  vi.mocked(contactService.contactInfo).mockResolvedValue([
    {
      heading: 'Contact',
      description: null,
      email: 'dev@example.com',
      phone: null,
      whatsapp: null,
      location: 'India',
      availability: null,
    },
  ]);
  vi.mocked(contactService.socialLinks).mockResolvedValue([
    {
      id: '1',
      platform: 'GitHub',
      label: 'GitHub Profile',
      url: 'https://github.com/example',
      show_footer: true,
    },
  ]);

  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  const { container } = render(
    <QueryClientProvider client={client}>
      <ContactDetails />
    </QueryClientProvider>,
  );

  expect(await screen.findByText('GitHub Profile')).toBeInTheDocument();
  expect(container.querySelector('.contact-social__link svg.contact-social__fallback')).not.toBeNull();
  expect(container.querySelector('img.contact-social__icon')).toBeNull();
});
