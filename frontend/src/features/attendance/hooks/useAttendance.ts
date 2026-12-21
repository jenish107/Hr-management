import { useCallback, useEffect, useState } from 'react';
import type { DateRange } from '../../../components/common/DatePicker';
import type { AttendanceFormValues, AttendanceRecord } from '../../../types/attendance.types';
import { getTodayIsoDate } from '../../../utils/formatDate';
import { attendanceService } from '../services/attendanceService';

export function useAttendance() {
  const [records, setRecords] = useState<AttendanceRecord[]>([]);
  const [dateRange, setDateRange] = useState<DateRange>(() => {
    const today = getTodayIsoDate();
    return { start: today, end: today };
  });
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadTick, setReloadTick] = useState(0);

  useEffect(() => {
    let active = true;
    attendanceService
      .getAll(dateRange)
      .then((data) => {
        if (!active) return;
        setRecords(data);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Failed to load attendance records.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [dateRange, reloadTick]);

  const loadAttendance = useCallback(async () => {
    setLoading(true);
    setError(null);
    setReloadTick((t) => t + 1);
  }, []);

  const recordAttendance = useCallback(
    async (form: AttendanceFormValues) => {
      const saved = await attendanceService.record(form);
      await loadAttendance();
      return saved;
    },
    [loadAttendance],
  );

  const recordSelfAttendance = useCallback(async () => {
    const result = await attendanceService.recordSelf();
    await loadAttendance();
    return result;
  }, [loadAttendance]);

  const deleteAttendance = useCallback(
    async (id: number) => {
      await attendanceService.remove(id);
      await loadAttendance();
    },
    [loadAttendance],
  );

  return {
    records,
    dateRange,
    setDateRange,
    loading,
    error,
    loadAttendance,
    recordAttendance,
    recordSelfAttendance,
    deleteAttendance,
  };
}
