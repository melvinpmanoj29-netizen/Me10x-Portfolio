// URL-only imports keep the SVG catalog out of the JavaScript bundle; browsers
// request only the icons that published links actually use.
const assets = import.meta.glob<string>('./platform-icons/*.svg', {
  eager: true, query: '?url&no-inline', import: 'default',
});
const aliases: Record<string, string> = {
  twitter: 'x', devto: 'devdotto', stackoverflow: 'stackoverflow',
  whatsappbusiness: 'whatsapp', youtubechannel: 'youtube', discordserver: 'discord',
};
const domains: Record<string, string> = {
  'github.com': 'github', 'linkedin.com': 'linkedin', 'lnkd.in': 'linkedin',
  'discord.com': 'discord', 'discord.gg': 'discord', 'discordapp.com': 'discord',
  'instagram.com': 'instagram', 'instagr.am': 'instagram',
  'youtube.com': 'youtube', 'youtu.be': 'youtube',
  'whatsapp.com': 'whatsapp', 'wa.me': 'whatsapp',
  'facebook.com': 'facebook', 'fb.com': 'facebook', 'fb.me': 'facebook',
  'twitter.com': 'x', 'x.com': 'x', 't.co': 'x',
  'telegram.org': 'telegram', 't.me': 'telegram',
  'reddit.com': 'reddit', 'redd.it': 'reddit', 'twitch.tv': 'twitch',
  'gitlab.com': 'gitlab', 'bitbucket.org': 'bitbucket',
  'stackoverflow.com': 'stackoverflow', 'dev.to': 'devdotto',
  'leetcode.com': 'leetcode', 'hackerrank.com': 'hackerrank',
  'codechef.com': 'codechef', 'codeforces.com': 'codeforces', 'kaggle.com': 'kaggle',
  'medium.com': 'medium', 'dribbble.com': 'dribbble', 'behance.net': 'behance',
  'threads.net': 'threads', 'threads.com': 'threads', 'bsky.app': 'bluesky',
  'hashnode.com': 'hashnode', 'npmjs.com': 'npm', 'nuget.org': 'nuget', 'docker.com': 'docker',
};

export function resolvePlatformIcon(platform: string, url: string) {
  const normalized = platform.toLowerCase().replace(/[^a-z0-9]/g, '');
  let slug = aliases[normalized] ?? normalized;
  try {
    const parsed = new URL(url);
    if (parsed.protocol === 'https:') {
      const hostname = parsed.hostname.toLowerCase();
      const match = Object.keys(domains).find(domain => hostname === domain || hostname.endsWith(`.${domain}`));
      if (match) slug = domains[match];
    }
  } catch { /* Invalid URLs cannot override the configured platform. */ }
  return { slug, assetUrl: assets[`./platform-icons/${slug}.svg`] };
}
