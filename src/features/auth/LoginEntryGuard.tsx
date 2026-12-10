import { hasAdminEntry } from './adminEntry';
import NotFoundPage from '../portfolio/NotFoundPage';
export function LoginEntryGuard({ children }: { children: React.ReactNode }) {
  return hasAdminEntry() ? <>{children}</> : <NotFoundPage />;
}
