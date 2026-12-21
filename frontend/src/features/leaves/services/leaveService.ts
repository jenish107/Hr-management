import { api } from '../../../services/api';
import type {
  CreateLeaveFormValues,
  LeaveRequest,
  LeaveStatus,
} from '../../../types/leave.types';

export const leaveService = {
  getAll: (status?: LeaveStatus | '') => {
    const params = new URLSearchParams();
    if (status) params.set('status', status);
    const query = params.toString();
    return api.get<LeaveRequest[]>(`/api/leaves${query ? `?${query}` : ''}`);
  },
  submit: (form: CreateLeaveFormValues) => api.post<LeaveRequest>('/api/leaves', form),
  review: (id: number, status: 'Approved' | 'Rejected', reviewerNote = '') =>
    api.patch<LeaveRequest>(`/api/leaves/${id}/review`, {
      status,
      reviewedBy: 'HR Admin',
      reviewerNote,
    }),
};

