import { expect, test } from 'vitest';
import { isAdminApiRoutePath, isAdminRoutePath, normalizeRoutePath } from './adminPath';

test('blocks admin routes across case, encoding, slash, and traversal variations', () => {
  const adminVariants = [
    '/admin',
    '/admin/',
    '/admin/login',
    '/admin/projects',
    '/Admin',
    '/ADMIN',
    '/Admin/login',
    '/aDmIn/settings',
    '//admin',
    '///admin/skills',
    '/%61dmin',
    '/%2561dmin',
    '/./admin',
    '/projects/../admin',
    '/projects/%2e%2e/admin',
    '/\\admin',
    '/admin?tab=users',
  ];

  for (const variant of adminVariants) {
    expect(isAdminRoutePath(variant), variant).toBe(true);
  }
});

test('allows non-admin routes and source paths', () => {
  const publicPaths = [
    '/',
    '/projects',
    '/achievements',
    '/resume',
    '/administrators',
    '/admin-guide',
    '/src/features/admin/AdminPage.tsx',
  ];

  for (const routePath of publicPaths) {
    expect(isAdminRoutePath(routePath), routePath).toBe(false);
  }

  expect(normalizeRoutePath('/Projects/../Admin')).toBe('/admin');
});

test('detects admin API paths across case and traversal variants', () => {
  for (const variant of ['/api/admin', '/API/Admin/skills', '/%61pi/admin/profile', '/projects/../api/admin/manage/categories']) {
    expect(isAdminApiRoutePath(variant), variant).toBe(true);
  }
  expect(isAdminApiRoutePath('/api/content/projects')).toBe(false);
});

