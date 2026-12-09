import { afterEach, expect, test, vi } from 'vitest';
import { login, session } from './adminService';

afterEach(() => vi.unstubAllGlobals());
test('login fetches a CSRF token and sends it with the authentication request', async () => {
  const mock = vi.fn().mockResolvedValueOnce({ ok: true, json: async () => ({ token: 'csrf-test' }) }).mockResolvedValueOnce({ ok: true });
  vi.stubGlobal('fetch', mock);
  await login('admin@example.invalid', 'test-password', '123456');
  expect(mock).toHaveBeenCalledTimes(2);
  expect(mock.mock.calls[1][1]).toMatchObject({ method: 'POST', credentials: 'same-origin', headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': 'csrf-test' }, body: JSON.stringify({ email: 'admin@example.invalid', password: 'test-password', code: '123456' }) });
});
test('login fails closed when CSRF token request fails', async () => {
  const mock = vi.fn().mockResolvedValue({ ok: false }); vi.stubGlobal('fetch', mock);
  await expect(login('admin@example.invalid', 'test-password', '123456')).rejects.toThrow();
  expect(mock).toHaveBeenCalledTimes(1);
});
test('session rejects a successful non-session response', async () => {
  vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true, json: async () => ({}) }));
  await expect(session()).resolves.toBe(false);
});
