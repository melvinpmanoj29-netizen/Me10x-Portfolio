import { Navigate } from 'react-router-dom';
import { useQuery } from '@tanstack/react-query';
import { session } from '../admin/adminService';
import { usePageSeo } from '../../lib/usePageSeo';
export function AdminGuard({ children }: { children: React.ReactNode }) { usePageSeo({ title: 'Administration | ME10X', description: 'Private administration.', path: '/admin', noindex: true }); const { data, isPending, isFetching } = useQuery({ queryKey: ['admin-session'], queryFn: session, retry: false, staleTime: 0 }); if (isPending || (!data && isFetching)) return <p role="status">Checking session…</p>; return data ? <>{children}</> : <Navigate to="/admin/login" replace />; }
