import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Shield, Users } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { Select } from '../../components/common/Select';
import { SkeletonTable } from '../../components/common/Skeleton';
import { StatusBadge } from '../../components/common/StatusBadge';
import { Tabs } from '../../components/common/Tabs';
import { ToggleSwitch } from '../../components/common/ToggleSwitch';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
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
  const queryClient = useQueryClient();
  const canManageUsers = hasPermission('user.manage');
  const canManageRoles = hasPermission('role.manage');
  const canViewRoles = hasPermission('role.view');

  const [tab, setTab] = useState<'users' | 'roles'>(canManageUsers ? 'users' : 'roles');
  const [selectedRoleId, setSelectedRoleId] = useState<number | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const usersQuery = useQuery({
    queryKey: queryKeys.users,
    queryFn: ({ signal }) => adminService.getUsers(signal),
    enabled: canManageUsers,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const rolesQuery = useQuery({
    queryKey: queryKeys.roles,
    queryFn: ({ signal }) => adminService.getRoles(signal),
    enabled: canViewRoles,
    staleTime: STALE_TIMES.STATIC,
  });

  const permissionsQuery = useQuery({
    queryKey: queryKeys.permissions,
    queryFn: ({ signal }) => adminService.getPermissions(signal),
    enabled: canViewRoles,
    staleTime: STALE_TIMES.STATIC,
  });

  const users = usersQuery.data ?? [];
  const roles = rolesQuery.data ?? [];

  const loading =
    (canManageUsers && usersQuery.isPending) ||
    (canViewRoles && (rolesQuery.isPending || permissionsQuery.isPending));

  const queryError =
    usersQuery.error ?? rolesQuery.error ?? permissionsQuery.error;
  const displayError = error ?? (queryError instanceof Error ? queryError.message : null);

  const updateUserRoleMutation = useMutation({
    mutationFn: ({ userId, role }: { userId: number; role: UserRole }) =>
      adminService.updateUserRole(userId, { role }),
    onSuccess: (updated) => {
      queryClient.setQueryData<ManagedUser[]>(queryKeys.users, (prev) =>
        (prev ?? []).map((u) => (u.id === updated.id ? updated : u)),
      );
      void queryClient.invalidateQueries({ queryKey: queryKeys.auditLogs.all });
      setNotice(`Updated role for ${updated.fullName} to ${updated.role}.`);
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Failed to update user role.');
    },
  });

  const updateUserStatusMutation = useMutation({
    mutationFn: ({ userId, isActive }: { userId: number; isActive: boolean }) =>
      adminService.updateUserStatus(userId, { isActive }),
    onSuccess: (updated) => {
      queryClient.setQueryData<ManagedUser[]>(queryKeys.users, (prev) =>
        (prev ?? []).map((item) => (item.id === updated.id ? updated : item)),
      );
      void queryClient.invalidateQueries({ queryKey: queryKeys.auditLogs.all });
      setNotice(`${updated.fullName} is now ${updated.isActive ? 'active' : 'deactivated'}.`);
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Failed to update account status.');
    },
  });

  const updateRolePermsMutation = useMutation({
    mutationFn: ({ roleId, perms }: { roleId: number; perms: string[] }) =>
      adminService.updateRolePermissions(roleId, perms),
    onSuccess: (updated) => {
      queryClient.setQueryData<RoleDefinition[]>(queryKeys.roles, (prev) =>
        (prev ?? []).map((r) => (r.id === updated.id ? updated : r)),
      );
      void queryClient.invalidateQueries({ queryKey: queryKeys.auditLogs.all });
      setNotice(`Updated permissions for ${updated.name}.`);
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Failed to update role permissions.');
    },
  });

  const handleRoleChange = (userId: number, nextRole: UserRole) => {
    setError(null);
    setNotice(null);
    updateUserRoleMutation.mutate({ userId, role: nextRole });
  };

  const handleStatusToggle = (u: ManagedUser) => {
    setError(null);
    setNotice(null);
    updateUserStatusMutation.mutate({ userId: u.id, isActive: !u.isActive });
  };

  const activeRole = roles.find((r) => r.id === selectedRoleId) ?? roles[0];

  const handleTogglePermission = (permKey: string) => {
    if (!activeRole || !canManageRoles || activeRole.code === 'SuperAdmin') return;
    const has = activeRole.permissions.includes(permKey);
    const nextPerms = has
      ? activeRole.permissions.filter((p) => p !== permKey)
      : [...activeRole.permissions, permKey];

    setError(null);
    setNotice(null);
    updateRolePermsMutation.mutate({ roleId: activeRole.id, perms: nextPerms });
  };

  const groupedPermissions = useMemo(() => {
    const list = permissionsQuery.data ?? [];
    return list.reduce<Record<string, PermissionDefinition[]>>((acc, perm) => {
      const bucket = acc[perm.module] ?? [];
      bucket.push(perm);
      acc[perm.module] = bucket;
      return acc;
    }, {});
  }, [permissionsQuery.data]);

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Access Control' }]} />

      <Tabs
        ariaLabel="Access control sections"
        value={tab}
        onChange={setTab}
        items={[
          ...(canManageUsers
            ? [{ value: 'users' as const, label: 'Users', badge: users.length, icon: <Users size={15} aria-hidden="true" /> }]
            : []),
          ...(canViewRoles
            ? [{ value: 'roles' as const, label: 'Roles & Permissions', badge: roles.length, icon: <Shield size={15} aria-hidden="true" /> }]
            : []),
        ]}
      />

      {displayError && <div className="state-box state-box--error" role="alert">{displayError}</div>}
      {notice && <div className="notice-banner" role="status">{notice}</div>}

      {loading ? (
        <section className="card">
          <SkeletonTable rows={6} columns={6} label="Loading access control" />
        </section>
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
                          onChange={(val) => handleRoleChange(u.id, val as UserRole)}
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
                        <ToggleSwitch
                          size="sm"
                          checked={u.isActive}
                          loading={
                            updateUserStatusMutation.isPending &&
                            updateUserStatusMutation.variables?.userId === u.id
                          }
                          disabled={
                            isSelf ||
                            (u.role === 'SuperAdmin' && currentUser?.role !== 'SuperAdmin')
                          }
                          ariaLabel={`Toggle active status for ${u.fullName}`}
                          showStateText
                          onChange={() => handleStatusToggle(u)}
                        />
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
                              onChange={() => handleTogglePermission(p.key)}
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
