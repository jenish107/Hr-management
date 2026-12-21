import { useEffect, useState, type ReactNode } from 'react';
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
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);

  const activeMeta = SIDEBAR_NAV_ITEMS.find((item) => pathname.startsWith(item.path));

  useEffect(() => {
    if (!mobileMenuOpen) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setMobileMenuOpen(false);
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [mobileMenuOpen]);

  return (
    <div className="app-shell">
      <Sidebar
        pendingLeavesCount={pendingLeavesCount}
        mobileOpen={mobileMenuOpen}
        onCloseMobile={() => setMobileMenuOpen(false)}
      />

      <div className="main-area">
        <Header
          title={activeMeta?.label ?? 'Dashboard'}
          onRefresh={refreshAll}
          onOpenMobileMenu={() => setMobileMenuOpen(true)}
        />
        <main className="page-content">{children ?? <Outlet />}</main>
      </div>
    </div>
  );
}
