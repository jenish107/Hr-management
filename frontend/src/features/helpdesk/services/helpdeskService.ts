import { api } from '../../../services/api';
import type {
  CreateHelpdeskTicketPayload,
  HelpdeskDetail,
  HelpdeskMessage,
  HelpdeskStatus,
  HelpdeskSummary,
  HelpdeskTicket,
} from '../types';

export const helpdeskService = {
  getOverview: (
    params?: { status?: string; category?: string; priority?: string; search?: string },
    signal?: AbortSignal,
  ) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.category && params.category !== 'All') qs.set('category', params.category);
    if (params?.priority && params.priority !== 'All') qs.set('priority', params.priority);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<{ summary: HelpdeskSummary; items: HelpdeskTicket[] }>(
      `/api/helpdesk/overview${query}`,
      { signal },
    );
  },

  getSummary: (signal?: AbortSignal) =>
    api.get<HelpdeskSummary>('/api/helpdesk/summary', { signal }),

  getAll: (
    params?: { status?: string; category?: string; priority?: string; search?: string },
    signal?: AbortSignal,
  ) => {
    const qs = new URLSearchParams();
    if (params?.status && params.status !== 'All') qs.set('status', params.status);
    if (params?.category && params.category !== 'All') qs.set('category', params.category);
    if (params?.priority && params.priority !== 'All') qs.set('priority', params.priority);
    if (params?.search?.trim()) qs.set('search', params.search.trim());
    const query = qs.toString() ? `?${qs.toString()}` : '';
    return api.get<HelpdeskTicket[]>(`/api/helpdesk${query}`, { signal });
  },

  getById: (id: number, signal?: AbortSignal) =>
    api.get<HelpdeskDetail>(`/api/helpdesk/${id}`, { signal }),

  create: (payload: CreateHelpdeskTicketPayload) =>
    api.post<HelpdeskTicket>('/api/helpdesk', payload),

  assign: (id: number, assignedToEmployeeId: number) =>
    api.post<HelpdeskTicket>(`/api/helpdesk/${id}/assign`, { assignedToEmployeeId }),

  addMessage: (id: number, message: string) =>
    api.post<HelpdeskMessage>(`/api/helpdesk/${id}/messages`, { message }),

  addInternalNote: (id: number, message: string) =>
    api.post<HelpdeskMessage>(`/api/helpdesk/${id}/internal-notes`, { message }),

  updateStatus: (id: number, status: HelpdeskStatus, resolutionSummary?: string) =>
    api.patch<HelpdeskTicket>(`/api/helpdesk/${id}/status`, { status, resolutionSummary }),

  linkAttachment: (id: number, documentId: number) =>
    api.post<HelpdeskTicket>(`/api/helpdesk/${id}/attachments`, { documentId }),

  close: (id: number, resolutionSummary?: string) =>
    api.post<HelpdeskTicket>(`/api/helpdesk/${id}/close`, {
      status: 'Closed',
      resolutionSummary,
    }),

  reopen: (id: number) => api.post<HelpdeskTicket>(`/api/helpdesk/${id}/reopen`, {}),
};

