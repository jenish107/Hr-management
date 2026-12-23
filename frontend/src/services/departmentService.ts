import type { Department, DepartmentFormValues } from '../types/department.types';
import { api } from './api';

export const departmentService = {
  getAll: (signal?: AbortSignal) => api.get<Department[]>('/api/departments', { signal }),
  create: (form: DepartmentFormValues) => api.post<Department>('/api/departments', form),
  update: (id: number, form: DepartmentFormValues) =>
    api.put<Department>(`/api/departments/${id}`, form),
  remove: (id: number) => api.delete<void>(`/api/departments/${id}`),
};

