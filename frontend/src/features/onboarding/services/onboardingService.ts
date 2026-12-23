import { api } from '../../../services/api';
import type {
  CreateOnboardingPayload,
  CreateOnboardingTaskPayload,
  OnboardingDetail,
  OnboardingRecord,
  OnboardingSummary,
  OnboardingTask,
  OnboardingTaskStatus,
} from '../types';

export const onboardingService = {
  getOverview: (params?: { status?: string; search?: string }, signal?: AbortSignal) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<{ summary: OnboardingSummary; items: OnboardingRecord[] }>(
      `/api/onboarding/overview${query}`,
      { signal },
    );
  },

  getSummary: (signal?: AbortSignal) =>
    api.get<OnboardingSummary>('/api/onboarding/summary', { signal }),

  getAll: (params?: { status?: string; search?: string }, signal?: AbortSignal) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<OnboardingRecord[]>(`/api/onboarding${query}`, { signal });
  },

  getById: (id: number, signal?: AbortSignal) =>
    api.get<OnboardingDetail>(`/api/onboarding/${id}`, { signal }),

  create: (payload: CreateOnboardingPayload) =>
    api.post<OnboardingRecord>('/api/onboarding', payload),

  submitForApproval: (id: number) =>
    api.post<OnboardingRecord>(`/api/onboarding/${id}/submit-approval`, {}),

  review: (id: number, action: 'Approved' | 'Rejected', comment?: string) =>
    api.post<OnboardingRecord>(`/api/onboarding/${id}/review`, { action, comment }),

  addTask: (onboardingId: number, payload: CreateOnboardingTaskPayload) =>
    api.post<OnboardingTask>(`/api/onboarding/${onboardingId}/tasks`, payload),

  updateTaskStatus: (onboardingId: number, taskId: number, status: OnboardingTaskStatus) =>
    api.patch<{ task: OnboardingTask; completionPercent: number }>(
      `/api/onboarding/${onboardingId}/tasks/${taskId}`,
      { status },
    ),

  deleteTask: (onboardingId: number, taskId: number) =>
    api.delete<{ deleted: boolean; completionPercent: number }>(
      `/api/onboarding/${onboardingId}/tasks/${taskId}`,
    ),

  linkDocument: (onboardingId: number, documentId: number) =>
    api.post<OnboardingRecord>(`/api/onboarding/${onboardingId}/documents/${documentId}`, {}),

  completeAndCreateEmployee: (id: number) =>
    api.post<{ record: OnboardingRecord; employee: { id: number; employeeCode: string } }>(
      `/api/onboarding/${id}/complete-and-create-employee`,
      {},
    ),
};

