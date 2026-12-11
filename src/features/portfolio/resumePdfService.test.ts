import { PDFDocument, PDFRawStream } from 'pdf-lib';
import { inflateSync } from 'node:zlib';
import { expect, test } from 'vitest';
import type { ResumeData } from './resumeBuilderService';
import { buildResumePdf, resumePdfFilename } from './resumePdfService';

function extractPdfContentText(bytes: Uint8Array): Promise<string> {
  return PDFDocument.load(bytes).then((doc) => {
    const chunks: string[] = [];
    for (const [, obj] of doc.context.enumerateIndirectObjects()) {
      if (obj instanceof PDFRawStream) {
        let raw: string;
        try {
          raw = inflateSync(obj.contents).toString('latin1');
        } catch {
          raw = Buffer.from(obj.contents).toString('latin1');
        }
        const decodedHex = [...raw.matchAll(/<([0-9a-fA-F]+)>\s*Tj/g)]
          .map((m) => Buffer.from(m[1], 'hex').toString('latin1'))
          .join('\n');
        chunks.push(decodedHex || raw);
      }
    }
    return chunks.join('\n');
  });
}

function makeResume(overrides: Partial<ResumeData> = {}): ResumeData {
  return {
    profile: {
      full_name: 'Melvin P Manoj',
      brand_name: 'ME10X',
      headline: 'Full Stack Developer ✦ India → Remote',
      tagline: null,
      bio: 'Building clean full-stack systems.',
      availability: null,
      portrait_media_id: null,
      portrait_alt: null,
      portrait_visible: false,
      portrait_position_x: 50,
      portrait_position_y: 40,
      portrait_layout: 'editorial',
    },
    skills: [{ id: 's1', name: 'TypeScript', category: 'Languages', is_learning: false }],
    experience: [{ id: 'e1', title: 'Full Stack Intern', organisation: 'Kaliweb', description: 'Built APIs.' }],
    education: [{ id: 'ed1', qualification: 'B.Tech CSE', institution: 'Jyothi Engineering College', description: 'Ongoing' }],
    achievements: [{ id: 'a1', title: 'Responsive Web Design', issuer: 'freeCodeCamp', earned_date: '2026-01-01', description: null }],
    projects: [
      {
        id: 'p1',
        title: 'ME10XLUXE',
        slug: 'me10xluxe',
        short_description: 'E-commerce platform',
        overview: null,
        problem_statement: null,
        solution: null,
        contributions: 'Backend and frontend',
        architecture: null,
        challenges: null,
        lessons_learned: null,
        project_type: 'Full Stack',
        project_state: null,
        repository_url: 'https://github.com/example/me10xluxe',
        live_demo_url: null,
        seo_title: null,
        seo_description: null,
        status: 'published',
        featured: true,
        display_order: 10,
      },
    ],
    relations: {
      technologies: { p1: ['React', 'ASP.NET Core'] },
      features: { p1: ['Role-based access'] },
      media: {},
    },
    contact: { heading: 'Contact', description: null, email: 'melvin@example.com', phone: null, whatsapp: null, location: 'India', availability: null },
    social: [{ id: 'so1', platform: 'github', label: 'GitHub', url: 'https://github.com/example', show_footer: true }],
    ...overrides,
  };
}

test('generates a valid PDF and updates PDF content when published portfolio data changes', async () => {
  const firstBytes = await buildResumePdf(makeResume());
  expect(Buffer.from(firstBytes.slice(0, 5)).toString('ascii')).toBe('%PDF-');
  const firstStreamText = await extractPdfContentText(firstBytes);
  expect(firstStreamText).toContain('MELVIN P MANOJ');
  expect(firstStreamText).toContain('ME10XLUXE');

  const secondBytes = await buildResumePdf(
    makeResume({
      skills: [
        { id: 's1', name: 'TypeScript', category: 'Languages', is_learning: false },
        { id: 's2', name: 'RustSystemsSkill', category: 'Languages', is_learning: true },
      ],
    }),
  );
  const secondStreamText = await extractPdfContentText(secondBytes);
  expect(secondStreamText).toContain('RustSystemsSkill');
  expect(Buffer.compare(Buffer.from(firstBytes), Buffer.from(secondBytes))).not.toBe(0);
});

test('formats safe PDF filename from full name', () => {
  expect(resumePdfFilename('Melvin P Manoj')).toBe('melvin-p-manoj-resume.pdf');
  expect(resumePdfFilename('   ')).toBe('resume.pdf');
});

test('paginates long content and preserves long organisation names', async () => {
  const organisation = 'International Software Engineering Research and Development Organisation';
  const bytes = await buildResumePdf(makeResume({ experience: Array.from({ length: 30 }, (_, i) => ({
    id: String(i), title: `Position ${i}`, organisation,
    description: 'Designed and delivered reliable software. '.repeat(10),
  })) }));
  expect((await PDFDocument.load(bytes)).getPageCount()).toBeGreaterThan(2);
  expect(await extractPdfContentText(bytes)).toContain(organisation);
});

test('rejects unsupported characters instead of silently losing résumé content', async () => {
  await expect(buildResumePdf(makeResume({ skills: [{ id: 's', name: '技能' }] }))).rejects.toThrow('unsupported');
});
