import { useQuery } from '@tanstack/react-query';
import { session } from '../admin/adminService';
import { usePageSeo } from '../../lib/usePageSeo';
import NotFoundPage from '../portfolio/NotFoundPage';

export function AdminGuard({ children }: { children: React.ReactNode }) {
  const { data, isPending, isFetching } = useQuery({
    queryKey: ['admin-session'],
    queryFn: session,
    retry: false,
    staleTime: 0,
    gcTime: 0,
  });
  usePageSeo({
    title: data ? 'Administration | ME10X' : 'Page not found | ME10X',
    description: data ? 'Private administration.' : 'Page not found.',
    path: data ? '/admin' : '/404',
    noindex: true,
  });
  if (isPending || (!data && isFetching)) return <p role="status">Loading…</p>;
  return data ? <>{children}</> : <NotFoundPage />;
}
