/** Shared shapes for portfolio API content. */
export type PublicationStatus = 'draft' | 'published' | 'archived';
export interface Project { id: string; title: string; slug: string; short_description: string | null; overview: string | null; problem_statement: string | null; solution: string | null; contributions: string | null; architecture: string | null; challenges: string | null; lessons_learned: string | null; project_type: string | null; project_state: string | null; repository_url: string | null; live_demo_url: string | null; seo_title: string | null; seo_description: string | null; status: PublicationStatus; featured: boolean; display_order: number; }
export interface Skill { id: string; name: string; description: string | null; featured: boolean; display_order: number; }
