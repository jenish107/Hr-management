import type { DateRange } from '../../../components/common/DatePicker';
import { env } from '../../../config/env';
import { api, getStoredToken } from '../../../services/api';
import type {
  AttendanceCorrection,
  AttendanceFormValues,
  AttendanceRecord,
  AttendanceStatus,
  CheckInOutPayload,
  CorrectionStatus,
  OfficeLocation,
  ShiftDefinition,
} from '../../../types/attendance.types';

export interface SelfAttendanceResponse {
  action: 'CheckedIn' | 'CheckedOut' | 'AlreadyCompleted';
  record: AttendanceRecord;
}

export const attendanceService = {
  getAll: (dateRange?: DateRange, signal?: AbortSignal) => {
    const params = new URLSearchParams();
    if (dateRange?.start) params.set('startDate', dateRange.start);
    if (dateRange?.end) params.set('endDate', dateRange.end);
    const query = params.toString();
    return api.get<AttendanceRecord[]>(`/api/attendance${query ? `?${query}` : ''}`, { signal });
  },
  record: (form: AttendanceFormValues) =>
    api.post<AttendanceRecord>('/api/attendance', {
      ...form,
      checkInTime: form.checkInTime || null,
      checkOutTime: form.checkOutTime || null,
    }),
  recordSelf: () => api.post<SelfAttendanceResponse>('/api/attendance/self', {}),
  checkIn: (payload: CheckInOutPayload) =>
    api.post<AttendanceRecord>('/api/attendance/check-in', payload),
  checkOut: (payload: CheckInOutPayload) =>
    api.post<AttendanceRecord>('/api/attendance/check-out', payload),
  startBreak: (label = 'Break') =>
    api.post<AttendanceRecord>('/api/attendance/breaks/start', { label }),
  endBreak: () => api.post<AttendanceRecord>('/api/attendance/breaks/end', {}),
  remove: (id: number) => api.delete<void>(`/api/attendance/${id}`),
  exportCsv: async (dateRange?: DateRange) => {
    const params = new URLSearchParams();
    if (dateRange?.start) params.set('startDate', dateRange.start);
    if (dateRange?.end) params.set('endDate', dateRange.end);
    const qs = params.toString();
    const token = getStoredToken();
    const res = await fetch(`${env.apiBaseUrl}/api/attendance/export${qs ? `?${qs}` : ''}`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    });
    if (!res.ok) throw new Error(`Attendance export failed (${res.status})`);
    const blob = await res.blob();
    const url = window.URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `attendance-${new Date().toISOString().slice(0, 10)}.csv`;
    document.body.appendChild(a);
    a.click();
    a.remove();
    window.URL.revokeObjectURL(url);
  },

  getOffices: (signal?: AbortSignal) =>
    api.get<OfficeLocation[]>('/api/attendance/offices', { signal }),
  createOffice: (payload: Omit<OfficeLocation, 'id'>) =>
    api.post<OfficeLocation>('/api/attendance/offices', payload),
  deleteOffice: (id: number) => api.delete<void>(`/api/attendance/offices/${id}`),

  getShifts: (signal?: AbortSignal) =>
    api.get<ShiftDefinition[]>('/api/attendance/shifts', { signal }),
  createShift: (payload: Omit<ShiftDefinition, 'id'>) =>
    api.post<ShiftDefinition>('/api/attendance/shifts', payload),
  deleteShift: (id: number) => api.delete<void>(`/api/attendance/shifts/${id}`),

  getCorrections: (signal?: AbortSignal) =>
    api.get<AttendanceCorrection[]>('/api/attendance/corrections', { signal }),
  createCorrection: (payload: {
    date: string;
    requestedCheckInTime?: string;
    requestedCheckOutTime?: string;
    requestedStatus: AttendanceStatus;
    reason: string;
  }) => api.post<AttendanceCorrection>('/api/attendance/corrections', payload),
  reviewCorrection: (
    id: number,
    payload: { status: CorrectionStatus; reviewerComment?: string },
  ) => api.patch<AttendanceCorrection>(`/api/attendance/corrections/${id}/review`, payload),
};
