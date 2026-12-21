import { api } from '../../../services/api';
import type { CompanySettings, UserRole } from '../../../types/auth.types';
import type {
  ManagedUser,
  PagedAuditLogsResult,
  PermissionDefinition,
  RoleDefinition,
} from '../types';

export const adminService = {
  getCompanySettings: () => api.get<CompanySettings>('/api/settings/company'),
  updateCompanySettings: (payload: CompanySettings) =>
    api.put<CompanySettings>('/api/settings/company', payload),

  getRoles: () => api.get<RoleDefinition[]>('/api/roles'),
  getPermissions: () => api.get<PermissionDefinition[]>('/api/roles/permissions'),
  updateRolePermissions: (roleId: number, permissions: string[]) =>
    api.put<RoleDefinition>(`/api/roles/${roleId}/permissions`, { permissions }),

  getUsers: () => api.get<ManagedUser[]>('/api/users'),
  updateUserRole: (
    userId: number,
    payload: { role: UserRole; employeeId?: number | null; departmentId?: number | null; reason?: string },
  ) => api.patch<ManagedUser>(`/api/users/${userId}/role`, payload),
  updateUserStatus: (userId: number, payload: { isActive: boolean; reason?: string }) =>
    api.patch<ManagedUser>(`/api/users/${userId}/status`, payload),

  getAuditLogs: (params: { module?: string; action?: string; page?: number; pageSize?: number }) => {
    const query = new URLSearchParams();
    if (params.module) query.set('module', params.module);
    if (params.action) query.set('action', params.action);
    if (params.page) query.set('page', String(params.page));
    if (params.pageSize) query.set('pageSize', String(params.pageSize));
    const qs = query.toString();
    return api.get<PagedAuditLogsResult>(`/api/audit-logs${qs ? `?${qs}` : ''}`);
  },
};

