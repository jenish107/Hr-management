import { LogOut, Moon, RefreshCw, Sun } from 'lucide-react';
import { appConfig } from '../../../config/appConfig';
import { useAuth } from '../../../hooks/useAuth';
import { useTheme } from '../../../hooks/useTheme';
import { Button } from '../../common/Button';

interface HeaderProps {
  title: string;
  onRefresh: () => void;
}

export function Header({ title, onRefresh }: HeaderProps) {
  const { theme, toggleTheme } = useTheme();
  const { logout } = useAuth();

  return (
    <header className="topbar">
      <div>
        <h1 className="page-title">{title}</h1>
        <p className="page-subtitle">{appConfig.subtitle}</p>
      </div>
      <div className="topbar-actions">
        <Button
          variant="secondary"
          onClick={toggleTheme}
          aria-label={theme === 'dark' ? 'Switch to light theme' : 'Switch to dark theme'}
        >
          {theme === 'dark' ? <Sun size={15} /> : <Moon size={15} />}
          <span>{theme === 'dark' ? 'Light' : 'Dark'}</span>
        </Button>
        <Button variant="secondary" onClick={onRefresh}>
          <RefreshCw size={15} />
          <span>Refresh Data</span>
        </Button>
        <Button variant="secondary" onClick={logout}>
          <LogOut size={15} />
          <span>Sign Out</span>
        </Button>
      </div>
    </header>
  );
}
