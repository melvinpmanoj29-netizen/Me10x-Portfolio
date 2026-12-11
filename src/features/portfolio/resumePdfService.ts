import { PDFDocument, StandardFonts, rgb, type PDFFont, type PDFPage } from 'pdf-lib';
import type { ResumeData } from './resumeBuilderService';

const PAGE_WIDTH = 595.28;
const PAGE_HEIGHT = 841.89;
const MARGIN = 38;
const CONTENT_WIDTH = PAGE_WIDTH - MARGIN * 2;
const TEXT_DARK = rgb(0.19, 0.24, 0.29);
const TEXT_MUTED = rgb(0.37, 0.44, 0.49);
const RULE_LIGHT = rgb(0.67, 0.73, 0.77);

/** Normalize decorative symbols, but never silently discard unsupported content. */
function sanitizeForFont(text: string, font: PDFFont): string {
  const normalized = text
    .replace(/\r\n?/g, '\n')
    .replace(/\t/g, '  ')
    .replace(/→/g, '->')
    .replace(/←/g, '<-')
    .replace(/↗/g, '')
    .replace(/✦/g, '*');
  let safe = '';
  for (const ch of normalized) {
    if (ch === '\n') {
      safe += ch;
      continue;
    }
    try {
      font.encodeText(ch);
      safe += ch;
    } catch {
      throw new Error('The résumé contains a character unsupported by the PDF font.');
    }
  }
  return safe;
}

function breakLongWord(word: string, font: PDFFont, size: number, maxWidth: number): string[] {
  const parts: string[] = [];
  let current = '';
  for (const ch of word) {
    const candidate = current + ch;
    if (current && font.widthOfTextAtSize(candidate, size) > maxWidth) {
      parts.push(current);
      current = ch;
    } else {
      current = candidate;
    }
  }
  if (current) parts.push(current);
  return parts;
}

function wrapText(raw: string, font: PDFFont, size: number, maxWidth: number): string[] {
  const text = sanitizeForFont(raw, font);
  const lines: string[] = [];
  for (const paragraph of text.split('\n')) {
    const trimmed = paragraph.trim();
    if (!trimmed) {
      if (lines.length > 0 && lines[lines.length - 1] !== '') lines.push('');
      continue;
    }
    const words = trimmed.split(/\s+/);
    let current = '';
    for (const word of words) {
      const candidate = current ? `${current} ${word}` : word;
      if (font.widthOfTextAtSize(candidate, size) <= maxWidth) {
        current = candidate;
      } else if (font.widthOfTextAtSize(word, size) > maxWidth) {
        if (current) lines.push(current);
        const broken = breakLongWord(word, font, size, maxWidth);
        lines.push(...broken.slice(0, -1));
        current = broken[broken.length - 1] ?? '';
      } else {
        if (current) lines.push(current);
        current = word;
      }
    }
    if (current) lines.push(current);
  }
  return lines;
}

export function resumePdfFilename(fullName: string): string {
  const slug = fullName
    .toLowerCase()
    .trim()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
  return slug ? `${slug}-resume.pdf` : 'resume.pdf';
}

export async function buildResumePdf(data: ResumeData): Promise<Uint8Array> {
  if (!data.profile) throw new Error('No published profile is available to build a résumé.');

  const pdf = await PDFDocument.create();
  const regular = await pdf.embedFont(StandardFonts.Helvetica);
  const bold = await pdf.embedFont(StandardFonts.HelveticaBold);

  pdf.setTitle(sanitizeForFont(`${data.profile.full_name} - Resume`, regular));
  pdf.setAuthor(sanitizeForFont(data.profile.full_name, regular));
  pdf.setSubject('Published portfolio resume');
  const now = new Date();
  pdf.setCreationDate(now);
  pdf.setModificationDate(now);

  const pages: PDFPage[] = [];
  const name = sanitizeForFont(data.profile.full_name.toUpperCase(), bold);
  const headerLines = wrapText(name, bold, 24, CONTENT_WIDTH);
  const headlineLines = wrapText(data.profile.headline || '', regular, 9, CONTENT_WIDTH);
  const firstTop = PAGE_HEIGHT - MARGIN - headerLines.length * 28 - headlineLines.length * 13 - 32;
  const dividerX = 211;
  const mainX = 229;
  const pageAt = (index: number) => {
    if (pages[index]) return pages[index];
    const p = pdf.addPage([PAGE_WIDTH, PAGE_HEIGHT]);
    pages.push(p);
    if (index === 0) {
      let top = PAGE_HEIGHT - MARGIN;
      for (const line of headerLines) {
        p.drawText(line, { x: MARGIN, y: top - 24, size: 24, font: bold, color: TEXT_DARK });
        top -= 28;
      }
      top -= 4;
      for (const line of headlineLines) {
        p.drawText(line, { x: MARGIN, y: top - 9, size: 9, font: regular, color: TEXT_MUTED });
        top -= 13;
      }
      p.drawLine({ start: { x: MARGIN, y: top - 12 }, end: { x: PAGE_WIDTH - MARGIN, y: top - 12 }, thickness: 1, color: TEXT_MUTED });
    } else {
      p.drawText('RESUME / CONTINUED', { x: MARGIN, y: PAGE_HEIGHT - 34, font: bold, size: 8, color: TEXT_MUTED });
    }
    const top = index === 0 ? firstTop : PAGE_HEIGHT - 60;
    p.drawLine({ start: { x: dividerX, y: top }, end: { x: dividerX, y: 55 }, thickness: 0.5, color: RULE_LIGHT });
    return p;
  };
  // Each column flows independently across the same pages. Text stays selectable.
  const column = (x: number, width: number, timeline: boolean) => {
    let index = 0;
    let y = firstTop;
    const space = (height: number) => {
      if (y - height < 55) { index++; y = PAGE_HEIGHT - 60; }
      return pageAt(index);
    };
    const text = (value: string, size = 9, strong = false, gap = 4, muted = false) => {
      const font = strong ? bold : regular;
      const lines = wrapText(value, font, size, width);
      for (const line of lines) {
        const p = space(size * 1.4);
        if (line) p.drawText(line, { x, y: y - size, size, font, color: muted ? TEXT_MUTED : TEXT_DARK });
        y -= size * 1.4;
      }
      y -= gap;
    };
    const heading = (value: string) => {
      const lines = wrapText(value.toUpperCase(), bold, 9, width);
      const p = space(lines.length * 13 + 38);
      if (timeline) p.drawCircle({ x: dividerX, y: y - 5, size: 3.5, color: TEXT_DARK });
      text(value.toUpperCase(), 9, true, 5);
      pageAt(index).drawLine({ start: { x, y }, end: { x: x + width, y }, thickness: 0.6, color: RULE_LIGHT });
      y -= 9;
    };
    const entry = (title: string, meta?: string | null) => {
      const titleHeight = wrapText(title, bold, 9.5, width).length * 13.3;
      const metaHeight = meta ? wrapText(meta, regular, 8.4, width).length * 11.76 : 0;
      space(Math.min(110, titleHeight + metaHeight + 24));
      text(title, 9.5, true, 2);
      if (meta) text(meta, 8.4, false, 4, true);
    };
    return { text, heading, entry, gap: () => { y -= 10; } };
  };
  pageAt(0);
  const side = column(MARGIN, 151, false);
  const main = column(mainX, PAGE_WIDTH - MARGIN - mainX, true);
  const contacts = [data.contact?.email, data.contact?.phone, data.contact?.location].filter((v): v is string => Boolean(v));
  const socials = data.social.filter(item => item.url.startsWith('https://'));
  if (contacts.length || socials.length) {
    side.heading('Contact');
    contacts.forEach(value => side.text(value, 8.5, false, 7));
    socials.forEach(item => { side.text(item.label, 8.5, true, 2); side.text(item.url.replace(/^https:\/\//, ''), 8, false, 8, true); });
    side.gap();
  }
  if (data.skills.length) {
    side.heading('Technical Skills');
    for (const category of new Set(data.skills.map(item => item.category || 'Other skills'))) {
      side.entry(category);
      side.text(data.skills.filter(item => (item.category || 'Other skills') === category).map(item => `${item.name}${item.is_learning ? ' (learning)' : ''}`).join(', '), 8.5, false, 10);
    }
  }
  if (data.profile.bio) { main.heading('Professional Summary'); main.text(data.profile.bio); main.gap(); }
  if (data.experience.length) {
    main.heading('Experience');
    for (const item of data.experience) { main.entry(item.title || 'Experience', item.organisation); if (item.description) main.text(item.description); main.gap(); }
  }
  if (data.education.length) {
    main.heading('Education');
    for (const item of data.education) { main.entry(item.qualification || 'Education', item.institution); if (item.description) main.text(item.description); main.gap(); }
  }
  if (data.projects.length) {
    main.heading('Projects');
    for (const project of data.projects) {
      main.entry(project.title, project.project_type);
      if (project.short_description) main.text(project.short_description);
      const techs = data.relations.technologies[project.id];
      if (techs?.length) main.text(`Stack: ${techs.join(' · ')}`, 8.2, false, 4, true);
      if (project.contributions) main.text(project.contributions);
      for (const feature of data.relations.features[project.id] || []) main.text(`- ${feature}`, 8.5, false, 2);
      if (project.repository_url?.startsWith('https://')) main.text(project.repository_url, 8, false, 4, true);
      main.gap();
    }
  }
  if (data.achievements.length) {
    main.heading('Certifications & Achievements');
    for (const item of data.achievements) {
      main.entry(item.title || 'Achievement', [item.issuer, item.earned_date?.slice(0, 10)].filter(Boolean).join(' | '));
      if (item.description) main.text(item.description);
      main.gap();
    }
  }
  pages.forEach((p, i) => {
    const label = `${i + 1} / ${pages.length}`;
    p.drawText(label, { x: PAGE_WIDTH - MARGIN - regular.widthOfTextAtSize(label, 8), y: 25, size: 8, font: regular, color: TEXT_MUTED });
  });

  return pdf.save();
}

export async function downloadResumePdf(data: ResumeData): Promise<string> {
  if (!data.profile) throw new Error('No published profile is available to build a résumé.');
  const bytes = await buildResumePdf(data);
  const filename = resumePdfFilename(data.profile.full_name);
  const copy = new Uint8Array(bytes.byteLength);
  copy.set(bytes);
  const blob = new Blob([copy.buffer], { type: 'application/pdf' });
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  document.body.appendChild(link);
  link.click();
  link.remove();
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
  return filename;
}
