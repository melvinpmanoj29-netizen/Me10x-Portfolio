const fields = {
  email: { label: 'Email address', placeholder: 'hello@example.com', mode: 'email', error: 'Enter an email address or leave it blank.' },
  phone: { label: 'Phone number', placeholder: '+91 98765 43210', mode: 'tel', error: 'Enter a phone number or leave it blank.' },
  whatsapp: { label: 'WhatsApp number or URL', placeholder: '+91 98765 43210 or https://wa.me/919876543210', mode: 'text', error: 'Enter an international number or an HTTPS WhatsApp link, or leave it blank.' },
  web: { label: 'HTTPS URL', placeholder: 'https://example.com/profile', mode: 'url', error: 'Enter an HTTPS URL without credentials or leave it blank.' },
} as const;

export function socialKind(platform: string) {
  switch (platform.toLowerCase().replace(/[\s_-]/g, '')) {
    case 'email': case 'mail': return 'email';
    case 'phone': case 'telephone': case 'tel': case 'mobile': return 'phone';
    case 'whatsapp': case 'whatsappbusiness': return 'whatsapp';
    default: return 'web';
  }
}

export const socialField = (platform: string) => fields[socialKind(platform)];

export function socialDestination(platform: string, input?: string | null): string | null {
  const value = input?.trim();
  if (!value || value.length > 2048 || /%0[ad]|[\r\n\t\\]/i.test(value)) return null;
  const kind = socialKind(platform);
  if (kind === 'email') {
    const address = value.replace(/^mailto:/i, '');
    return address.length <= 254 && /^[a-z0-9_+'-]+(?:\.[a-z0-9_+'-]+)*@(?:[a-z0-9](?:[a-z0-9-]*[a-z0-9])?\.)+[a-z]{2,}$/i.test(address)
      ? 'mailto:' + address : null;
  }
  if (kind === 'phone' || kind === 'whatsapp') {
    const number = kind === 'phone' ? value.replace(/^tel:/i, '') : value;
    if (/^\+?[0-9 ().-]+$/.test(number)) {
      const digits = number.replace(/\D/g, '');
      if (digits.length < 7 || digits.length > 15) return null;
      if (kind === 'whatsapp') return digits.startsWith('0') ? null : 'https://wa.me/' + digits;
      return 'tel:' + (number.startsWith('+') ? '+' : '') + digits;
    }
    if (kind === 'phone') return null;
  }
  if (!/^https:\/\/[^/?#@\s]+(?:[/?#][^\s]*)?$/i.test(value)) return null;
  try {
    const url = new URL(value);
    if (url.username || url.password || !url.hostname) return null;
    if (kind === 'whatsapp' && (url.port || !/^(wa\.me|([a-z0-9-]+\.)*whatsapp\.com)$/i.test(url.hostname))) return null;
    return url.href;
  } catch { return null; }
}
