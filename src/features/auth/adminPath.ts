function decodePercentPass(value: string): string {
  return value.replace(/%[0-9a-fA-F]{2}/g, (match) => {
    try {
      return decodeURIComponent(match);
    } catch {
      return match;
    }
  });
}

export function normalizeRoutePath(rawUrl: string): string {
  const rawPath = rawUrl.split(/[?#]/, 1)[0] ?? '/';
  let decoded = rawPath;
  for (let pass = 0; pass < 2; pass += 1) {
    const next = decodePercentPass(decoded);
    if (next === decoded) break;
    decoded = next;
  }

  const segments: string[] = [];
  for (const segment of decoded.replace(/\\/g, '/').split('/')) {
    if (!segment || segment === '.') continue;
    if (segment === '..') {
      segments.pop();
      continue;
    }
    segments.push(segment);
  }

  return segments.length === 0 ? '/' : `/${segments.join('/').toLowerCase()}`;
}

export function isAdminRoutePath(rawUrl: string): boolean {
  const normalized = normalizeRoutePath(rawUrl);
  return normalized === '/admin' || normalized.startsWith('/admin/');
}

export function isAdminApiRoutePath(rawUrl: string): boolean {
  const normalized = normalizeRoutePath(rawUrl);
  return normalized === '/api/admin' || normalized.startsWith('/api/admin/');
}

