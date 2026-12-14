import { expect, test } from 'vitest';
import { socialDestination } from './socialDestination';

test.each([
  ['Email', 'dev+work@example.org', 'mailto:dev+work@example.org'],
  ['E-mail', 'mailto:hello@example.org', 'mailto:hello@example.org'],
  ['Phone', 'tel:+1 (555) 123-4567', 'tel:+15551234567'],
  ['WhatsApp', '+91 98765 43210', 'https://wa.me/919876543210'],
  ['WhatsApp', 'https://api.whatsapp.com/send?phone=123456789', 'https://api.whatsapp.com/send?phone=123456789'],
  ['GitHub', 'https://github.com/example', 'https://github.com/example'],
])('generates the %s destination for %s', (platform, input, expected) => {
  expect(socialDestination(platform, input)).toBe(expected);
});

test.each([
  ['Custom', null], ['Phone', '  '], ['Custom', 'javascript:alert(1)'], ['Web', 'http://example.org'],
  ['Web', 'https://user@example.org'], ['Web', '//example.org'], ['Web', 'mailto:dev@example.org'],
  ['Email', 'me@example.org%0abcc:x@example.org'], ['Email', 'me@example.org?subject=test'],
  ['Phone', 'tel:123;ext=42'], ['WhatsApp', 'https://wa.me.example.org/123'],
  ['WhatsApp', 'https://whatsapp.com@evil.example/'], ['WhatsApp', '123'],
])('leaves missing or invalid %s input %s inert', (platform, input) => {
  expect(socialDestination(platform, input)).toBeNull();
});
