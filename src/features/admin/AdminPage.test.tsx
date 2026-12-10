import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { MemoryRouter } from 'react-router-dom';
import { afterEach, expect, test, vi } from 'vitest';
import AdminPage from './AdminPage';
import * as adminService from './adminService';

vi.mock('./managedService', () => ({ managedList: vi.fn().mockResolvedValue([]), managedWrite: vi.fn() }));
vi.mock('./adminService', () => ({
  achievements: vi.fn(),
  adminProject: vi.fn(),
  adminProjects: vi.fn(),
  createAchievement: vi.fn(),
  createEducation: vi.fn(),
  createExperience: vi.fn(),
  createProject: vi.fn(),
  createSkill: vi.fn(),
  deleteAchievement: vi.fn(),
  deleteEducation: vi.fn(),
  deleteExperience: vi.fn(),
  deleteMedia: vi.fn(),
  deleteProject: vi.fn(),
  deleteSkill: vi.fn(),
  educationItems: vi.fn(),
  experiences: vi.fn(),
  gallery: vi.fn(),
  logout: vi.fn(),
  mediaItems: vi.fn(),
  portraitSettings: vi.fn(),
  profileSettings: vi.fn(),
  removeGalleryItem: vi.fn(),
  saveGalleryItem: vi.fn(),
  savePortrait: vi.fn(),
  saveProfile: vi.fn(),
  saveProjectSeo: vi.fn(),
  skills: vi.fn(),
  updateAchievement: vi.fn(),
  updateEducation: vi.fn(),
  updateExperience: vi.fn(),
  updateMediaStatus: vi.fn(),
  updateProject: vi.fn(),
  updateSkill: vi.fn(),
  upload: vi.fn(),
}));

afterEach(() => {
  cleanup();
  vi.resetAllMocks();
});

test('renders CMS shell, sidebar navigation, and Media Library layout', async () => {
  vi.mocked(adminService.skills).mockResolvedValue([]);
  vi.mocked(adminService.adminProjects).mockResolvedValue([]);
  vi.mocked(adminService.achievements).mockResolvedValue([]);
  vi.mocked(adminService.experiences).mockResolvedValue([]);
  vi.mocked(adminService.educationItems).mockResolvedValue([]);
  vi.mocked(adminService.mediaItems).mockResolvedValue([
    { id: 'm1', name: 'Profile portrait', mimeType: 'image/jpeg', altText: 'Portrait', status: 'published' },
    { id: 'm2', name: 'Résumé', mimeType: 'application/pdf', altText: null, status: 'draft' },
  ]);

  const client = new QueryClient({ defaultOptions: { queries: { retry: false } } });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter>
        <AdminPage />
      </MemoryRouter>
    </QueryClientProvider>,
  );

  expect(screen.getByText('ME10X / CMS')).toBeInTheDocument();
  expect(screen.getByText('Administrator')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Media Library' }));
  expect(await screen.findByRole('heading', { name: 'Media Library' })).toBeInTheDocument();
  expect(screen.getByText('Upload files')).toBeInTheDocument();
  expect(await screen.findByText('Profile portrait')).toBeInTheDocument();
  expect(screen.getByText('JPEG')).toBeInTheDocument();
  expect(screen.getByText('Microsoft SQL Server storage')).toBeInTheDocument();

  fireEvent.click(screen.getByRole('button', { name: 'Achievements & Certificates' }));
  expect(await screen.findByRole('heading', { name: 'Achievements & Certificates' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Add record' })).toBeInTheDocument();
});
