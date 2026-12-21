import { NavLink } from 'react-router-dom';
import { appConfig } from '../../../config/appConfig';
import { useAuth } from '../../../hooks/useAuth';
import { SIDEBAR_NAV_ITEMS } from './navItems';

interface SidebarProps {
  pendingLeavesCount: number;
}

export function Sidebar({ pendingLeavesCount }: SidebarProps) {
  const { user, hasPermission } = useAuth();
  const visibleNavItems = SIDEBAR_NAV_ITEMS.filter((item) => {
    if (item.requiredPermission && !hasPermission(item.requiredPermission)) return false;
    if (item.anyOfPermissions && !item.anyOfPermissions.some((p) => hasPermission(p))) return false;
    return true;
  });

  return (
    <aside className="sidebar">
      <div className="brand">
        <div className="brand-mark">PP</div>
        <div>
          <div className="brand-name">{appConfig.appName}</div>
          <div className="brand-tag">HR Management</div>
        </div>
      </div>

      <nav className="nav-list" aria-label="Primary Navigation">
        {visibleNavItems.map(({ path, label, icon: Icon }) => (
          <NavLink
            key={path}
            to={path}
            className={({ isActive }) =>
              `nav-item ${isActive ? 'nav-item--active' : ''}`
            }
          >
            <Icon size={18} />
            <span>{label}</span>
            {path === '/leaves' && pendingLeavesCount > 0 && (
              <span className="nav-pill">{pendingLeavesCount}</span>
            )}
          </NavLink>
        ))}
      </nav>

      <div className="sidebar-footer">
        {user && (
          <div className="stack-pill">
            {user.fullName} ({user.roleDisplayName ?? user.role})
          </div>
        )}
        <div className="api-hint">{user?.email ?? `API: ${appConfig.apiHint}`}</div>
      </div>
    </aside>
  );
}
