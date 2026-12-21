import type { DateRange } from '../../../components/common/DatePicker';
import { api } from '../../../services/api';
import type { AttendanceFormValues, AttendanceRecord } from '../../../types/attendance.types';

export interface SelfAttendanceResponse {
  action: 'CheckedIn' | 'CheckedOut' | 'AlreadyCompleted';
  record: AttendanceRecord;
}

export const attendanceService = {
  getAll: (dateRange?: DateRange) => {
    const params = new URLSearchParams();
    if (dateRange?.start) params.set('startDate', dateRange.start);
    if (dateRange?.end) params.set('endDate', dateRange.end);
    const query = params.toString();
    return api.get<AttendanceRecord[]>(`/api/attendance${query ? `?${query}` : ''}`);
  },
  record: (form: AttendanceFormValues) =>
    api.post<AttendanceRecord>('/api/attendance', {
      ...form,
      checkInTime: form.checkInTime || null,
      checkOutTime: form.checkOutTime || null,
    }),
  recordSelf: () => api.post<SelfAttendanceResponse>('/api/attendance/self', {}),
  remove: (id: number) => api.delete<void>(`/api/attendance/${id}`),
};
