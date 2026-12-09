import type { ReactNode } from 'react';
export function SectionHeading({ eyebrow, title, children }: { eyebrow: string; title: string; children?: ReactNode }) { return <header><p className="eyebrow">{eyebrow}</p><h1 className="display page-title">{title}</h1>{children}</header>; }
