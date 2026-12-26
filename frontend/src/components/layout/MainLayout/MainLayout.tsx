import { useEffect, useState, type ReactNode } from 'react';
import { Outlet, useLocation } from 'react-router-dom';
import { useHrApp } from '../../../hooks/useHrApp';
import { Header } from '../Header';
import { SIDEBAR_NAV_ITEMS, Sidebar } from '../Sidebar';

const SIDEBAR_STORAGE_KEY = 'pp_sidebar_collapsed';

interface MainLayoutProps {
  children?: ReactNode;
}

export function MainLayout({ children }: MainLayoutProps) {
  const { pathname } = useLocation();
  const { pendingLeavesCount, refreshAll } = useHrApp();
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [sidebarCollapsed, setSidebarCollapsed] = useState(() => {
    try {
      return localStorage.getItem(SIDEBAR_STORAGE_KEY) === '1';
    } catch {
      return false;
    }
  });

  const activeMeta = SIDEBAR_NAV_ITEMS.find((item) => pathname.startsWith(item.path));

  const toggleSidebarCollapse = () => {
    setSidebarCollapsed((prev) => {
      const next = !prev;
      try {
        localStorage.setItem(SIDEBAR_STORAGE_KEY, next ? '1' : '0');
      } catch {
        // Ignore storage errors
      }
      return next;
    });
  };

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
        collapsed={sidebarCollapsed}
        onToggleCollapse={toggleSidebarCollapse}
        onCloseMobile={() => setMobileMenuOpen(false)}
      />

      <div className="main-area">
        <Header
          title={activeMeta?.label ?? 'Dashboard'}
          onRefresh={refreshAll}
          onOpenMobileMenu={() => setMobileMenuOpen(true)}
        />
        <main className="page-content">
          <div key={pathname} className="page-enter">
            {children ?? <Outlet />}
          </div>
        </main>
      </div>
    </div>
  );
}
