import { PDFDocument, StandardFonts, rgb, type PDFFont, type PDFPage } from 'pdf-lib';
import type { ResumeData } from './resumeBuilderService';

const PAGE_WIDTH = 595.28;
const PAGE_HEIGHT = 841.89;
const MARGIN = 46;
const FOOTER_HEIGHT = 28;
const CONTENT_WIDTH = PAGE_WIDTH - MARGIN * 2;

const TEXT_DARK = rgb(0.08, 0.08, 0.08);
const TEXT_MUTED = rgb(0.32, 0.30, 0.27);
const ACCENT_GOLD = rgb(0.64, 0.50, 0.27);
const RULE_DARK = rgb(0.16, 0.16, 0.16);
const RULE_LIGHT = rgb(0.75, 0.72, 0.67);

/** Replace characters outside WinAnsi so StandardFonts never fail during PDF serialization. */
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
      safe += ' ';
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
  let page: PDFPage = pdf.addPage([PAGE_WIDTH, PAGE_HEIGHT]);
  pages.push(page);
  let y = PAGE_HEIGHT - MARGIN;

  const ensureSpace = (needed: number) => {
    if (y - needed < MARGIN + FOOTER_HEIGHT) {
      page = pdf.addPage([PAGE_WIDTH, PAGE_HEIGHT]);
      pages.push(page);
      y = PAGE_HEIGHT - MARGIN;
    }
  };

  const drawCentered = (text: string, opts: { font?: PDFFont; size?: number; lineHeight?: number; color?: ReturnType<typeof rgb>; spaceAfter?: number } = {}) => {
    const font = opts.font ?? regular;
    const size = opts.size ?? 10;
    const lineHeight = opts.lineHeight ?? size * 1.4;
    const color = opts.color ?? TEXT_DARK;
    for (const line of wrapText(text, font, size, CONTENT_WIDTH)) {
      if (!line) continue;
      ensureSpace(lineHeight);
      const width = font.widthOfTextAtSize(line, size);
      page.drawText(line, { x: Math.max(MARGIN, (PAGE_WIDTH - width) / 2), y: y - size, size, font, color });
      y -= lineHeight;
    }
    if (opts.spaceAfter) y -= opts.spaceAfter;
  };

  const drawLines = (
    text: string,
    opts: { font?: PDFFont; size?: number; lineHeight?: number; color?: ReturnType<typeof rgb>; indent?: number; spaceAfter?: number } = {},
  ) => {
    const font = opts.font ?? regular;
    const size = opts.size ?? 9.8;
    const lineHeight = opts.lineHeight ?? size * 1.45;
    const color = opts.color ?? TEXT_DARK;
    const indent = opts.indent ?? 0;
    const lines = wrapText(text, font, size, CONTENT_WIDTH - indent);
    for (const line of lines) {
      if (line === '') {
        y -= lineHeight * 0.45;
        continue;
      }
      ensureSpace(lineHeight);
      page.drawText(line, { x: MARGIN + indent, y: y - size, size, font, color });
      y -= lineHeight;
    }
    if (opts.spaceAfter) y -= opts.spaceAfter;
  };

  const drawBullet = (text: string) => {
    const size = 9.4;
    const lineHeight = size * 1.42;
    const lines = wrapText(text, regular, size, CONTENT_WIDTH - 16);
    for (let i = 0; i < lines.length; i++) {
      const line = lines[i];
      if (!line) continue;
      ensureSpace(lineHeight);
      if (i === 0) page.drawText('-', { x: MARGIN + 6, y: y - size, size, font: bold, color: ACCENT_GOLD });
      page.drawText(line, { x: MARGIN + 16, y: y - size, size, font: regular, color: TEXT_DARK });
      y -= lineHeight;
    }
  };

  const drawEntryHeader = (title: string, rightMeta?: string | null) => {
    ensureSpace(26);
    const leftSafe = sanitizeForFont(title, bold);
    const rightSafe = rightMeta ? sanitizeForFont(rightMeta, bold) : '';
    const rightWidth = rightSafe ? bold.widthOfTextAtSize(rightSafe, 9) : 0;
    const maxLeft = rightSafe ? CONTENT_WIDTH - rightWidth - 12 : CONTENT_WIDTH;
    const leftLines = wrapText(leftSafe, bold, 10.4, maxLeft);

    for (let i = 0; i < leftLines.length; i++) {
      ensureSpace(14);
      page.drawText(leftLines[i], { x: MARGIN, y: y - 10.4, size: 10.4, font: bold, color: TEXT_DARK });
      if (i === 0 && rightSafe) {
        page.drawText(rightSafe, {
          x: PAGE_WIDTH - MARGIN - rightWidth,
          y: y - 9.5,
          size: 9,
          font: bold,
          color: TEXT_MUTED,
        });
      }
      y -= 14;
    }
  };

  const drawSectionHeading = (heading: string) => {
    ensureSpace(36);
    y -= 9;
    const safe = sanitizeForFont(heading.toUpperCase(), bold);
    page.drawText(safe, { x: MARGIN, y: y - 10.5, size: 10.5, font: bold, color: TEXT_DARK });
    y -= 15;
    page.drawLine({ start: { x: MARGIN, y }, end: { x: PAGE_WIDTH - MARGIN, y }, thickness: 0.75, color: RULE_LIGHT });
    y -= 8;
  };

  // Top gold accent rule + centered executive header
  page.drawLine({ start: { x: MARGIN, y: PAGE_HEIGHT - 26 }, end: { x: PAGE_WIDTH - MARGIN, y: PAGE_HEIGHT - 26 }, thickness: 2.2, color: ACCENT_GOLD });
  drawCentered(data.profile.full_name, { font: bold, size: 21, lineHeight: 25, spaceAfter: 2 });
  if (data.profile.headline) {
    drawCentered(data.profile.headline, { font: bold, size: 10.5, color: TEXT_MUTED, spaceAfter: 3 });
  }
  const contactLine = [data.contact?.email, data.contact?.phone, data.contact?.location].filter(Boolean).join('  |  ');
  if (contactLine) {
    drawCentered(contactLine, { size: 9, color: TEXT_MUTED, spaceAfter: 1 });
  }
  const httpsLinks = data.social.filter((x) => x.url.startsWith('https://'));
  if (httpsLinks.length > 0) {
    drawCentered(httpsLinks.map((x) => `${x.label}: ${x.url}`).join('  |  '), { size: 8.8, color: TEXT_MUTED, spaceAfter: 4 });
  }
  y -= 4;
  page.drawLine({ start: { x: MARGIN, y }, end: { x: PAGE_WIDTH - MARGIN, y }, thickness: 1.2, color: RULE_DARK });
  y -= 6;

  // Professional Summary
  if (data.profile.bio) {
    drawSectionHeading('Professional Summary');
    drawLines(data.profile.bio, { size: 9.8, spaceAfter: 4 });
  }

  // Technical Skills
  if (data.skills.length > 0) {
    drawSectionHeading('Technical Skills');
    const categories = [...new Set(data.skills.map((x) => x.category || 'Other skills'))];
    for (const category of categories) {
      const items = data.skills
        .filter((x) => (x.category || 'Other skills') === category)
        .map((x) => `${x.name}${x.is_learning ? ' (learning)' : ''}`)
        .join(', ');
      drawLines(`${category}: ${items}`, { size: 9.6, spaceAfter: 2 });
    }
  }

  // Experience
  if (data.experience.length > 0) {
    drawSectionHeading('Experience');
    for (const item of data.experience) {
      drawEntryHeader(item.title || 'Experience', item.organisation);
      if (item.description) drawLines(item.description, { size: 9.6, spaceAfter: 5 });
      else y -= 4;
    }
  }

  // Education
  if (data.education.length > 0) {
    drawSectionHeading('Education');
    for (const item of data.education) {
      drawEntryHeader(item.qualification || 'Education', item.institution);
      if (item.description) drawLines(item.description, { size: 9.6, spaceAfter: 5 });
      else y -= 4;
    }
  }

  // Projects
  if (data.projects.length > 0) {
    drawSectionHeading('Projects');
    for (const project of data.projects) {
      drawEntryHeader(project.title, project.project_type);
      if (project.short_description) drawLines(project.short_description, { size: 9.6, spaceAfter: 2 });
      const techs = data.relations.technologies[project.id];
      if (techs?.length) drawLines(`Stack: ${techs.join(' · ')}`, { size: 9.2, color: TEXT_MUTED, spaceAfter: 2 });
      if (project.contributions) drawLines(project.contributions, { size: 9.6, spaceAfter: 2 });
      const features = data.relations.features[project.id];
      if (features?.length) {
        for (const feature of features) drawBullet(feature);
      }
      if (project.repository_url?.startsWith('https://')) {
        drawLines(project.repository_url, { size: 9, color: TEXT_MUTED, spaceAfter: 2 });
      }
      y -= 5;
    }
  }

  // Certifications & Achievements
  if (data.achievements.length > 0) {
    drawSectionHeading('Certifications & Achievements');
    for (const item of data.achievements) {
      drawEntryHeader(item.title || 'Achievement', item.earned_date ? item.earned_date.slice(0, 10) : null);
      if (item.issuer) drawLines(item.issuer, { size: 9.2, color: TEXT_MUTED, spaceAfter: 1 });
      if (item.description) drawLines(item.description, { size: 9.6, spaceAfter: 4 });
      else y -= 4;
    }
  }

  // Page footers
  const nameFooter = sanitizeForFont(data.profile.full_name, regular);
  const total = pages.length;
  for (let i = 0; i < total; i++) {
    const p = pages[i];
    const footerY = 24;
    p.drawLine({ start: { x: MARGIN, y: footerY + 10 }, end: { x: PAGE_WIDTH - MARGIN, y: footerY + 10 }, thickness: 0.5, color: RULE_LIGHT });
    p.drawText(nameFooter, { x: MARGIN, y: footerY, size: 8, font: regular, color: TEXT_MUTED });
    const pageLabel = `Page ${i + 1} of ${total}`;
    const labelW = regular.widthOfTextAtSize(pageLabel, 8);
    p.drawText(pageLabel, { x: PAGE_WIDTH - MARGIN - labelW, y: footerY, size: 8, font: regular, color: TEXT_MUTED });
  }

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
