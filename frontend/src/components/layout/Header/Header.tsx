import { Bell, LogOut, Menu, Moon, RefreshCw, Sun } from 'lucide-react';
import { Link } from 'react-router-dom';
import { appConfig } from '../../../config/appConfig';
import { useAuth } from '../../../hooks/useAuth';
import { useTheme } from '../../../hooks/useTheme';
import { Button } from '../../common/Button';

interface HeaderProps {
  title: string;
  onRefresh: () => void;
  onOpenMobileMenu?: () => void;
}

export function Header({ title, onRefresh, onOpenMobileMenu }: HeaderProps) {
  const { theme, toggleTheme } = useTheme();
  const { logout } = useAuth();

  return (
    <header className="topbar">
      <div className="topbar-left">
        <button
          type="button"
          className="mobile-menu-btn"
          onClick={onOpenMobileMenu}
          aria-label="Open navigation menu"
        >
          <Menu size={19} />
        </button>
        <div className="topbar-heading">
          <h1 className="page-title">{title}</h1>
          <p className="page-subtitle">{appConfig.subtitle}</p>
        </div>
      </div>

      <div className="topbar-actions">
        <Link
          to="/notifications"
          className="icon-btn topbar-icon-link"
          title="Notifications"
          aria-label="Notifications"
        >
          <Bell size={16} aria-hidden="true" />
        </Link>

        <Button
          variant="secondary"
          size="sm"
          onClick={toggleTheme}
          aria-label={theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
        >
          {theme === 'dark' ? <Sun size={15} aria-hidden="true" /> : <Moon size={15} aria-hidden="true" />}
          <span className="topbar-btn-label">{theme === 'dark' ? 'Light' : 'Dark'}</span>
        </Button>

        <Button variant="secondary" size="sm" onClick={onRefresh} aria-label="Refresh data">
          <RefreshCw size={15} aria-hidden="true" />
          <span className="topbar-btn-label">Refresh</span>
        </Button>

        <Button variant="secondary" size="sm" onClick={logout} aria-label="Sign out">
          <LogOut size={15} aria-hidden="true" />
          <span className="topbar-btn-label">Sign Out</span>
        </Button>
      </div>
    </header>
  );
}
