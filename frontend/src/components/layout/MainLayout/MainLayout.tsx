import type { ReactNode } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { useHrApp } from '../../../hooks/useHrApp';
import { Header } from '../Header';
import { SIDEBAR_NAV_ITEMS, Sidebar } from '../Sidebar';

interface MainLayoutProps {
  children?: ReactNode;
}

export function MainLayout({ children }: MainLayoutProps) {
  const { pathname } = useLocation();
  const { pendingLeavesCount, refreshAll } = useHrApp();

  const activeMeta = SIDEBAR_NAV_ITEMS.find((item) => pathname.startsWith(item.path));

  return (
    <div className="app-shell">
      <Sidebar pendingLeavesCount={pendingLeavesCount} />

      <div className="main-area">
        <Header title={activeMeta?.label ?? 'Dashboard'} onRefresh={refreshAll} />
        <main className="page-content">{children ?? <Outlet />}</main>
      </div>
    </div>
  );
}

