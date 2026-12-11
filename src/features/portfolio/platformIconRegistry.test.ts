import { expect, test } from 'vitest';
import { resolvePlatformIcon } from './platformIconRegistry';

test.each([
  ['Instagram', 'https://example.com', 'instagram'],
  ['My photos', 'https://www.instagram.com/example', 'instagram'],
  ['Videos', 'https://youtu.be/example', 'youtube'],
  ['Channel', 'https://m.youtube.com/@example', 'youtube'],
  ['Message me', 'https://wa.me/123', 'whatsapp'],
  ['Contact', 'https://api.whatsapp.com/send', 'whatsapp'],
  ['Community', 'https://discord.gg/example', 'discord'],
  ['Twitter', 'https://example.com', 'x'],
])('resolves %s at %s to a bundled logo', (platform, url, slug) => {
  const resolved = resolvePlatformIcon(platform, url);
  expect(resolved.slug).toBe(slug);
  expect(resolved.assetUrl).toBeTruthy();
});

test('does not match lookalike hosts or unsafe URL schemes', () => {
  for (const url of ['https://notinstagram.com', 'https://instagram.com.example.org', 'javascript://instagram.com']) {
    expect(resolvePlatformIcon('Custom', url).assetUrl).toBeUndefined();
  }
});
