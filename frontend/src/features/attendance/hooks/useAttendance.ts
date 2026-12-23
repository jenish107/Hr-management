import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useState } from 'react';
import type { DateRange } from '../../../components/common/DatePicker';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import type { AttendanceFormValues } from '../../../types/attendance.types';
import { getTodayIsoDate } from '../../../utils/formatDate';
import { attendanceService } from '../services/attendanceService';

export function useAttendance(enabled = true) {
  const queryClient = useQueryClient();

  const [dateRange, setDateRange] = useState<DateRange>(() => {
    const today = getTodayIsoDate();
    return { start: today, end: today };
  });

  const query = useQuery({
    queryKey: queryKeys.attendance.list(dateRange),
    queryFn: ({ signal }) => attendanceService.getAll(dateRange, signal),
    enabled,
    staleTime: STALE_TIMES.MEDIUM,
  });

  const loadAttendance = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.attendance.all });
  }, [queryClient]);

  const recordMutation = useMutation({
    mutationFn: (form: AttendanceFormValues) => attendanceService.record(form),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.attendance.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const recordSelfMutation = useMutation({
    mutationFn: () => attendanceService.recordSelf(),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.attendance.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => attendanceService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.attendance.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const recordAttendance = useCallback(
    (form: AttendanceFormValues) => recordMutation.mutateAsync(form),
    [recordMutation],
  );

  const recordSelfAttendance = useCallback(
    () => recordSelfMutation.mutateAsync(),
    [recordSelfMutation],
  );

  const deleteAttendance = useCallback(
    (id: number) => deleteMutation.mutateAsync(id),
    [deleteMutation],
  );

  return {
    records: query.data ?? [],
    dateRange,
    setDateRange,
    loading: query.isPending && enabled,
    error: query.error instanceof Error ? query.error.message : null,
    loadAttendance,
    recordAttendance,
    recordSelfAttendance,
    deleteAttendance,
  };
}
