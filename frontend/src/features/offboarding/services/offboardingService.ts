import { api } from '../../../services/api';
import type {
  CompleteOffboardingPayload,
  CreateOffboardingPayload,
  CreateOffboardingTaskPayload,
  OffboardingDetail,
  OffboardingRecord,
  OffboardingSummary,
  OffboardingTask,
  OffboardingTaskStatus,
  SaveExitInterviewPayload,
} from '../types';

export const offboardingService = {
  getOverview: (params?: { status?: string; search?: string }, signal?: AbortSignal) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<{ summary: OffboardingSummary; items: OffboardingRecord[] }>(
      `/api/offboarding/overview${query}`,
      { signal },
    );
  },

  getSummary: (signal?: AbortSignal) =>
    api.get<OffboardingSummary>('/api/offboarding/summary', { signal }),

  getAll: (params?: { status?: string; search?: string }, signal?: AbortSignal) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<OffboardingRecord[]>(`/api/offboarding${query}`, { signal });
  },

  getById: (id: number, signal?: AbortSignal) =>
    api.get<OffboardingDetail>(`/api/offboarding/${id}`, { signal }),

  create: (payload: CreateOffboardingPayload) =>
    api.post<OffboardingRecord>('/api/offboarding', payload),

  submitForApproval: (id: number) =>
    api.post<OffboardingRecord>(`/api/offboarding/${id}/submit-approval`, {}),

  review: (id: number, action: 'Approved' | 'Rejected', comment?: string) =>
    api.post<OffboardingRecord>(`/api/offboarding/${id}/review`, { action, comment }),

  addTask: (offboardingId: number, payload: CreateOffboardingTaskPayload) =>
    api.post<OffboardingTask>(`/api/offboarding/${offboardingId}/tasks`, payload),

  updateTaskStatus: (
    offboardingId: number,
    taskId: number,
    status: OffboardingTaskStatus,
    completionNotes?: string,
  ) =>
    api.patch<{ task: OffboardingTask; clearancePercent: number }>(
      `/api/offboarding/${offboardingId}/tasks/${taskId}`,
      { status, completionNotes },
    ),

  saveExitInterview: (id: number, payload: SaveExitInterviewPayload) =>
    api.post<OffboardingRecord>(`/api/offboarding/${id}/exit-interview`, payload),

  complete: (id: number, payload: CompleteOffboardingPayload) =>
    api.post<{ record: OffboardingRecord; accountDeactivatedNow: boolean }>(
      `/api/offboarding/${id}/complete`,
      payload,
    ),
};

