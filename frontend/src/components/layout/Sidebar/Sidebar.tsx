import { Layers, PanelLeftClose, PanelLeftOpen, X } from 'lucide-react';
import { NavLink } from 'react-router-dom';
import { appConfig } from '../../../config/appConfig';
import { useAuth } from '../../../hooks/useAuth';
import { SIDEBAR_NAV_GROUPS, SIDEBAR_NAV_ITEMS } from './navItems';

interface SidebarProps {
  pendingLeavesCount: number;
  mobileOpen?: boolean;
  collapsed?: boolean;
  onToggleCollapse?: () => void;
  onCloseMobile?: () => void;
}

function getInitials(name?: string): string {
  if (!name) return 'PP';
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
}

export function Sidebar({
  pendingLeavesCount,
  mobileOpen = false,
  collapsed = false,
  onToggleCollapse,
  onCloseMobile,
}: SidebarProps) {
  const { user, hasPermission } = useAuth();
  const visibleNavItems = SIDEBAR_NAV_ITEMS.filter((item) => {
    if (item.requiredPermission && !hasPermission(item.requiredPermission)) return false;
    if (item.anyOfPermissions && !item.anyOfPermissions.some((p) => hasPermission(p))) return false;
    return true;
  });

  return (
    <>
      {mobileOpen && (
        <div
          className="sidebar-backdrop"
          onClick={onCloseMobile}
          aria-hidden="true"
        />
      )}
      <aside
        className={`sidebar ${mobileOpen ? 'sidebar--open' : ''} ${collapsed ? 'sidebar--collapsed' : ''}`}
        aria-label="Sidebar Navigation"
      >
        <div className="sidebar-brand-row">
          <div className="brand">
            <div className="brand-mark" aria-hidden="true">
              <Layers size={19} strokeWidth={2.2} />
            </div>
            <div className="brand-copy">
              <div className="brand-name">{appConfig.appName}</div>
              <div className="brand-tag">Enterprise HR Suite</div>
            </div>
          </div>
          {onToggleCollapse && (
            <button
              type="button"
              className="sidebar-collapse-btn"
              onClick={onToggleCollapse}
              title={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
              aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
              aria-expanded={!collapsed}
            >
              {collapsed ? <PanelLeftOpen size={15} /> : <PanelLeftClose size={15} />}
            </button>
          )}
          <button
            type="button"
            className="sidebar-close-btn"
            onClick={onCloseMobile}
            aria-label="Close navigation menu"
          >
            <X size={18} />
          </button>
        </div>

        <nav className="nav-list" aria-label="Primary Navigation">
          {SIDEBAR_NAV_GROUPS.map((group) => {
            const items = visibleNavItems.filter((item) => item.group === group);
            if (items.length === 0) return null;
            return (
              <div key={group} className="nav-group">
                <div className="nav-group-label">{group}</div>
                {items.map(({ path, label, icon: Icon }) => (
                  <NavLink
                    key={path}
                    to={path}
                    onClick={onCloseMobile}
                    title={collapsed ? label : undefined}
                    className={({ isActive }) =>
                      `nav-item ${isActive ? 'nav-item--active' : ''}`
                    }
                  >
                    <Icon size={17} strokeWidth={1.9} aria-hidden="true" />
                    <span className="nav-item-label">{label}</span>
                    {path === '/leaves' && pendingLeavesCount > 0 && (
                      <span
                        className="nav-pill"
                        aria-label={`${pendingLeavesCount} pending leave requests`}
                      >
                        {pendingLeavesCount}
                      </span>
                    )}
                  </NavLink>
                ))}
              </div>
            );
          })}
        </nav>

        <div className="sidebar-footer">
          <div className="sidebar-user-card" title={collapsed ? (user?.fullName ?? 'Team Member') : undefined}>
            <div className="avatar avatar--sm" aria-hidden="true">
              {getInitials(user?.fullName)}
            </div>
            <div className="sidebar-user-meta">
              <div className="stack-pill">{user?.fullName ?? 'Team Member'}</div>
              <div className="api-hint">
                {user?.roleDisplayName ?? user?.role ?? appConfig.apiHint}
              </div>
            </div>
          </div>
        </div>
      </aside>
    </>
  );
}
