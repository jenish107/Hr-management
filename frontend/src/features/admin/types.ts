import type { UserRole } from '../../types/auth.types';

export interface RoleDefinition {
  id: number;
  code: string;
  name: string;
  description: string;
  hierarchyLevel: number;
  isSystem: boolean;
  permissions: string[];
}

export interface PermissionDefinition {
  id: number;
  key: string;
  module: string;
  description: string;
}

export interface ManagedUser {
  id: number;
  fullName: string;
  email: string;
  role: UserRole;
  isActive: boolean;
  isVerified: boolean;
  employeeId?: number | null;
  departmentId?: number | null;
  createdAtUtc: string;
  lastLoginAtUtc?: string | null;
}

export interface AuditLogEntry {
  id: number;
  actorUserId?: number | null;
  actorEmail: string;
  actorRole: string;
  action: string;
  module: string;
  entityType: string;
  entityId?: string | null;
  beforeJson?: string | null;
  afterJson?: string | null;
  ipAddress?: string | null;
  notes?: string | null;
  timestampUtc: string;
}

export interface PagedAuditLogsResult {
  items: AuditLogEntry[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
