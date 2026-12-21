import { Shield, Users } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { adminService } from '../../features/admin/services/adminService';
import type { ManagedUser, PermissionDefinition, RoleDefinition } from '../../features/admin/types';
import { useAuth } from '../../hooks/useAuth';
import type { UserRole } from '../../types/auth.types';

const ROLE_OPTIONS: { value: UserRole; label: string }[] = [
  { value: 'Employee', label: 'Employee' },
  { value: 'TeamLeader', label: 'Team Leader' },
  { value: 'Manager', label: 'Manager' },
  { value: 'HR', label: 'Admin / HR' },
  { value: 'SuperAdmin', label: 'Super Admin' },
];

export function AccessControlPage() {
  const { user: currentUser, hasPermission } = useAuth();
  const canManageUsers = hasPermission('user.manage');
  const canManageRoles = hasPermission('role.manage');
  const canViewRoles = hasPermission('role.view');

  const [tab, setTab] = useState<'users' | 'roles'>(canManageUsers ? 'users' : 'roles');
  const [users, setUsers] = useState<ManagedUser[]>([]);
  const [roles, setRoles] = useState<RoleDefinition[]>([]);
  const [permissions, setPermissions] = useState<PermissionDefinition[]>([]);
  const [selectedRoleId, setSelectedRoleId] = useState<number | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    Promise.all([
      canManageUsers ? adminService.getUsers() : Promise.resolve([]),
      canViewRoles ? adminService.getRoles() : Promise.resolve([]),
      canViewRoles ? adminService.getPermissions() : Promise.resolve([]),
    ])
      .then(([userList, roleList, permList]) => {
        if (!active) return;
        setUsers(userList);
        setRoles(roleList);
        setPermissions(permList);
        setSelectedRoleId((prev) => prev ?? (roleList.length > 0 ? roleList[0].id : null));
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Unable to load access control data.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [canManageUsers, canViewRoles]);

  const handleRoleChange = async (userId: number, nextRole: UserRole) => {
    setError(null);
    setNotice(null);
    try {
      const updated = await adminService.updateUserRole(userId, { role: nextRole });
      setUsers((prev) => prev.map((u) => (u.id === userId ? updated : u)));
      setNotice(`Updated role for ${updated.fullName} to ${nextRole}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update user role.');
    }
  };

  const handleStatusToggle = async (u: ManagedUser) => {
    setError(null);
    setNotice(null);
    try {
      const updated = await adminService.updateUserStatus(u.id, { isActive: !u.isActive });
      setUsers((prev) => prev.map((item) => (item.id === u.id ? updated : item)));
      setNotice(`${updated.fullName} is now ${updated.isActive ? 'active' : 'deactivated'}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update account status.');
    }
  };

  const activeRole = roles.find((r) => r.id === selectedRoleId) ?? roles[0];

  const handleTogglePermission = async (permKey: string) => {
    if (!activeRole || !canManageRoles || activeRole.code === 'SuperAdmin') return;
    const has = activeRole.permissions.includes(permKey);
    const nextPerms = has
      ? activeRole.permissions.filter((p) => p !== permKey)
      : [...activeRole.permissions, permKey];

    setError(null);
    setNotice(null);
    try {
      const updated = await adminService.updateRolePermissions(activeRole.id, nextPerms);
      setRoles((prev) => prev.map((r) => (r.id === updated.id ? updated : r)));
      setNotice(`Updated permissions for ${updated.name}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update role permissions.');
    }
  };

  const groupedPermissions = permissions.reduce<Record<string, PermissionDefinition[]>>((acc, perm) => {
    const list = acc[perm.module] ?? [];
    list.push(perm);
    acc[perm.module] = list;
    return acc;
  }, {});

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Access Control' }]} />

      <div className="tab-group" role="tablist" aria-label="Access control sections">
        {canManageUsers && (
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'users'}
            className={`tab-btn ${tab === 'users' ? 'tab-btn--active' : ''}`}
            onClick={() => setTab('users')}
          >
            <Users size={15} aria-hidden="true" />
            <span>Users ({users.length})</span>
          </button>
        )}
        {canViewRoles && (
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'roles'}
            className={`tab-btn ${tab === 'roles' ? 'tab-btn--active' : ''}`}
            onClick={() => setTab('roles')}
          >
            <Shield size={15} aria-hidden="true" />
            <span>Roles &amp; Permissions ({roles.length})</span>
          </button>
        )}
      </div>

      {error && <div className="state-box state-box--error" role="alert">{error}</div>}
      {notice && <div className="notice-banner" role="status">{notice}</div>}

      {loading ? (
        <div className="state-box">Loading access control...</div>
      ) : tab === 'users' ? (
        <section className="card">
          <div className="card-header">
            <h2>User Accounts</h2>
            <span className="muted-text">Role changes and account status updates are audit-logged</span>
          </div>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>ID</th>
                  <th>User</th>
                  <th>Role</th>
                  <th>Status</th>
                  <th>Verified</th>
                  <th>Last Login</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {users.map((u) => {
                  const isSelf = currentUser?.id === u.id;
                  const roleChoices =
                    currentUser?.role === 'SuperAdmin'
                      ? ROLE_OPTIONS
                      : ROLE_OPTIONS.filter((r) => r.value !== 'SuperAdmin');
                  return (
                    <tr key={u.id}>
                      <td><code>#{u.id}</code></td>
                      <td>
                        <div className="row-title">{u.fullName}</div>
                        <div className="muted-text">{u.email}</div>
                      </td>
                      <td style={{ minWidth: 160 }}>
                        <Select
                          value={u.role}
                          disabled={!canManageUsers || (u.role === 'SuperAdmin' && currentUser?.role !== 'SuperAdmin')}
                          options={roleChoices}
                          onChange={(val) => void handleRoleChange(u.id, val as UserRole)}
                        />
                      </td>
                      <td>
                        <StatusBadge status={u.isActive ? 'Active' : 'Inactive'} />
                      </td>
                      <td>{u.isVerified ? 'Yes' : 'Pending'}</td>
                      <td className="muted-text">
                        {u.lastLoginAtUtc ? new Date(u.lastLoginAtUtc).toLocaleString() : 'Never'}
                      </td>
                      <td>
                        <Button
                          variant="secondary"
                          size="sm"
                          disabled={isSelf || (u.role === 'SuperAdmin' && currentUser?.role !== 'SuperAdmin')}
                          onClick={() => void handleStatusToggle(u)}
                        >
                          {u.isActive ? 'Deactivate' : 'Activate'}
                        </Button>
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
        </section>
      ) : (
        <section className="card stack-md">
          <div className="card-header">
            <h2>Permission Matrix</h2>
            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
              {roles.map((r) => (
                <Button
                  key={r.id}
                  size="sm"
                  variant={activeRole?.id === r.id ? 'primary' : 'secondary'}
                  onClick={() => setSelectedRoleId(r.id)}
                >
                  {r.name}
                </Button>
              ))}
            </div>
          </div>

          {activeRole && (
            <>
              <div className="muted-text" style={{ fontSize: 13 }}>
                <strong style={{ color: 'var(--text)' }}>{activeRole.name}</strong> —{' '}
                {activeRole.description}{' '}
                {activeRole.code === 'SuperAdmin' && '(Full access — cannot be restricted)'}
              </div>

              <div className="two-col-grid">
                {Object.entries(groupedPermissions).map(([moduleName, modulePerms]) => (
                  <div
                    key={moduleName}
                    style={{
                      padding: 14,
                      border: '1px solid var(--border)',
                      borderRadius: 10,
                      background: 'var(--surface-muted)',
                    }}
                  >
                    <div style={{ fontWeight: 600, fontSize: 13, marginBottom: 10 }}>{moduleName}</div>
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                      {modulePerms.map((p) => {
                        const checked =
                          activeRole.code === 'SuperAdmin' ||
                          activeRole.permissions.includes(p.key);
                        return (
                          <label
                            key={p.key}
                            style={{
                              display: 'flex',
                              alignItems: 'flex-start',
                              gap: 8,
                              fontSize: 12,
                              cursor: canManageRoles && activeRole.code !== 'SuperAdmin' ? 'pointer' : 'default',
                            }}
                          >
                            <input
                              type="checkbox"
                              checked={checked}
                              disabled={!canManageRoles || activeRole.code === 'SuperAdmin'}
                              onChange={() => void handleTogglePermission(p.key)}
                            />
                            <span>
                              <code>{p.key}</code>
                              <div className="muted-text">{p.description}</div>
                            </span>
                          </label>
                        );
                      })}
                    </div>
                  </div>
                ))}
              </div>
            </>
          )}
        </section>
      )}
    </div>
  );
}
