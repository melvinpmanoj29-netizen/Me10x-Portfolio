import { afterEach, expect, test, vi } from 'vitest';
import { apiUrl } from './apiUrl';

afterEach(() => vi.unstubAllEnvs());

test('apiUrl builds relative path when VITE_API_BASE_URL is empty and trims trailing slashes in production', () => {
  vi.stubEnv('VITE_API_BASE_URL', '');
  expect(apiUrl('/api/content/profile')).toBe('/api/content/profile');
  expect(apiUrl('api/health')).toBe('/api/health');

  vi.stubEnv('VITE_API_BASE_URL', 'https://me10x-portfolio-api.onrender.com///');
  expect(apiUrl('/api/auth/session')).toBe('https://me10x-portfolio-api.onrender.com/api/auth/session');
});
