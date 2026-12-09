import { PublicSection } from '../portfolio/PublicSection';
import { usePageSeo } from '../../lib/usePageSeo';
export default function AchievementsPage() { usePageSeo({ title: 'Achievements | ME10X', description: 'Achievements and certifications by Melvin P Manoj.', path: '/achievements' }); return <PublicSection table="achievements" title="Achievements & certifications" description="Learning, milestones and recognition along the way." page />; }
