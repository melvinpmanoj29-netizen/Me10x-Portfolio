import { Outlet } from 'react-router-dom';
import { Footer } from '../../components/layout/Footer';
import { Navigation } from '../../components/layout/Navigation';
export function AppShell() { return <><Navigation /><main><Outlet /></main><Footer /></>; }
