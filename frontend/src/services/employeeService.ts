import type {
  Employee,
  EmployeeFormValues,
  EmployeeStatus,
  PagedEmployeesResult,
} from '../types/employee.types';
import { api } from './api';

export interface EmployeeQueryFilters {
  search?: string;
  departmentId?: string;
  status?: EmployeeStatus | '';
  page?: number;
  pageSize?: number;
}

export const employeeService = {
  getAll: (filters: EmployeeQueryFilters = {}) => {
    const params = new URLSearchParams();
    if (filters.search?.trim()) params.set('search', filters.search.trim());
    if (filters.departmentId) params.set('departmentId', filters.departmentId);
    if (filters.status) params.set('status', filters.status);
    if (filters.page) params.set('page', String(filters.page));
    if (filters.pageSize) params.set('pageSize', String(filters.pageSize));
    const query = params.toString();
    return api.get<PagedEmployeesResult>(`/api/employees${query ? `?${query}` : ''}`);
  },
  create: (form: EmployeeFormValues) => api.post<Employee>('/api/employees', form),
  update: (id: number, form: EmployeeFormValues) =>
    api.put<Employee>(`/api/employees/${id}`, form),
  remove: (id: number) => api.delete<void>(`/api/employees/${id}`),
};
