import { env } from '../config/env';
import type {
  Designation,
  DesignationFormValues,
  Employee,
  EmployeeFormValues,
  EmployeeHistoryEntry,
  EmployeeLifecyclePayload,
  EmployeeStatus,
  PagedEmployeesResult,
} from '../types/employee.types';
import { api, getStoredToken } from './api';

export interface EmployeeQueryParams {
  search?: string;
  departmentId?: string;
  designationId?: string;
  status?: EmployeeStatus | '';
  page?: number;
  pageSize?: number;
}

function buildEmployeeQuery(params?: EmployeeQueryParams): string {
  const query = new URLSearchParams();
  if (params?.search?.trim()) query.set('search', params.search.trim());
  if (params?.departmentId) query.set('departmentId', params.departmentId);
  if (params?.designationId) query.set('designationId', params.designationId);
  if (params?.status) query.set('status', params.status);
  if (params?.page) query.set('page', String(params.page));
  if (params?.pageSize) query.set('pageSize', String(params.pageSize));
  const qs = query.toString();
  return qs ? `?${qs}` : '';
}

export const employeeService = {
  getAll: (params?: EmployeeQueryParams, signal?: AbortSignal) =>
    api.get<PagedEmployeesResult>(`/api/employees${buildEmployeeQuery(params)}`, { signal }),
  getById: (id: number, signal?: AbortSignal) =>
    api.get<Employee>(`/api/employees/${id}`, { signal }),
  create: (payload: EmployeeFormValues) => api.post<Employee>('/api/employees', payload),
  update: (id: number, payload: EmployeeFormValues) =>
    api.put<Employee>(`/api/employees/${id}`, payload),
  remove: (id: number) => api.delete<void>(`/api/employees/${id}`),
  getHistory: (id: number, signal?: AbortSignal) =>
    api.get<EmployeeHistoryEntry[]>(`/api/employees/${id}/history`, { signal }),
  transitionLifecycle: (id: number, payload: EmployeeLifecyclePayload) =>
    api.post<Employee>(`/api/employees/${id}/lifecycle`, payload),
  exportCsv: async (params?: Omit<EmployeeQueryParams, 'page' | 'pageSize'>) => {
    const token = getStoredToken();
    const res = await fetch(`${env.apiBaseUrl}/api/employees/export${buildEmployeeQuery(params)}`, {
      method: 'GET',
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    });
    if (!res.ok) {
      throw new Error(`CSV export failed with status ${res.status}`);
    }
    const blob = await res.blob();
    const url = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `employees-${new Date().toISOString().slice(0, 10)}.csv`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.URL.revokeObjectURL(url);
  },

  getDesignations: (departmentId?: number, signal?: AbortSignal) => {
    const qs = departmentId ? `?departmentId=${departmentId}` : '';
    return api.get<Designation[]>(`/api/designations${qs}`, { signal });
  },
  createDesignation: (payload: DesignationFormValues) =>
    api.post<Designation>('/api/designations', payload),
  updateDesignation: (id: number, payload: DesignationFormValues) =>
    api.put<Designation>(`/api/designations/${id}`, payload),
  deleteDesignation: (id: number) => api.delete<void>(`/api/designations/${id}`),
};
