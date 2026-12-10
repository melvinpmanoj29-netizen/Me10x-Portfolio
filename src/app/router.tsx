import { lazy, Suspense } from 'react';
import { createBrowserRouter, Outlet } from 'react-router-dom';
import { AppShell } from './shells/AppShell';
import { LoginEntryGuard } from '../features/auth/LoginEntryGuard';
import { AdminGuard } from '../features/auth/AdminGuard';
import { LoadingSkeleton } from '../components/ui/LoadingSkeleton';

const HomePage = lazy(() => import('../features/portfolio/HomePage'));
const ProjectsPage = lazy(() => import('../features/projects/ProjectsPage'));
const ProjectDetailPage = lazy(() => import('../features/projects/ProjectDetailPage'));
const AchievementsPage = lazy(() => import('../features/achievements/AchievementsPage'));
const ResumePage = lazy(() => import('../features/portfolio/ResumePage'));
const AdminLoginPage = lazy(() => import('../features/auth/AdminLoginPage'));
const AdminPage = lazy(() => import('../features/admin/AdminPage'));
const NotFoundPage = lazy(() => import('../features/portfolio/NotFoundPage'));
const Page = () => <Suspense fallback={<LoadingSkeleton label="Loading page" />}><Outlet /></Suspense>;

export const router = createBrowserRouter([{ element: <Page />, children: [
  { element: <AppShell />, children: [{ path: '/', element: <HomePage /> }, { path: '/projects', element: <ProjectsPage /> }, { path: '/projects/:slug', element: <ProjectDetailPage /> }, { path: '/achievements', element: <AchievementsPage /> }, { path: '/resume', element: <ResumePage /> }] },
  { path: '/admin/login', element: <LoginEntryGuard><AdminLoginPage /></LoginEntryGuard> },
  { path: '/admin/*', element: <AdminGuard><AdminPage /></AdminGuard> },
  { path: '*', element: <NotFoundPage /> },
] }]);
