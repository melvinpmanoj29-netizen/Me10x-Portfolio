import { Outlet } from 'react-router-dom';
import { Footer } from '../../components/layout/Footer';
import { Navigation } from '../../components/layout/Navigation';
import { usePortfolioMotion } from '../../features/portfolio/usePortfolioMotion';
export function AppShell() {
  const content = usePortfolioMotion();
  return <><Navigation /><main ref={content}><Outlet /></main><Footer /></>;
}
