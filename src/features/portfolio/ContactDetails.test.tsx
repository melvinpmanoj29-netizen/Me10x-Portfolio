import { cleanup, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { afterEach, expect, test, vi } from 'vitest';
import { ContactDetails } from './ContactDetails';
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

test('renders social links with auto-resolved platform icon URLs', async () => {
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
  const img = container.querySelector('img.contact-social__icon');
  expect(img).not.toBeNull();
  expect(img?.getAttribute('src')).toContain('/api/social/icon?platform=GitHub');
});
