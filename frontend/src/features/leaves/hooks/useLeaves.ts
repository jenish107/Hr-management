import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useState } from 'react';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import type { CreateLeaveFormValues, LeaveStatus } from '../../../types/leave.types';
import { leaveService } from '../services/leaveService';

export function useLeaves(enabled = true) {
  const queryClient = useQueryClient();
  const [statusFilter, setStatusFilter] = useState<LeaveStatus | ''>('');

  const query = useQuery({
    queryKey: queryKeys.leaves.list(statusFilter),
    queryFn: ({ signal }) => leaveService.getAll(statusFilter, signal),
    enabled,
    staleTime: STALE_TIMES.MEDIUM,
  });

  const loadLeaves = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.leaves.all });
  }, [queryClient]);

  const submitMutation = useMutation({
    mutationFn: (form: CreateLeaveFormValues) => leaveService.submit(form),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.leaves.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const reviewMutation = useMutation({
    mutationFn: ({
      id,
      status,
      reviewerNote,
    }: {
      id: number;
      status: 'Approved' | 'Rejected';
      reviewerNote?: string;
    }) => leaveService.review(id, status, reviewerNote),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.leaves.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const submitLeaveRequest = useCallback(
    (form: CreateLeaveFormValues) => submitMutation.mutateAsync(form),
    [submitMutation],
  );

  const reviewLeaveRequest = useCallback(
    (id: number, status: 'Approved' | 'Rejected', reviewerNote?: string) =>
      reviewMutation.mutateAsync({ id, status, reviewerNote }),
    [reviewMutation],
  );

  return {
    leaves: query.data ?? [],
    statusFilter,
    setStatusFilter,
    loading: query.isPending && enabled,
    error: query.error instanceof Error ? query.error.message : null,
    loadLeaves,
    submitLeaveRequest,
    reviewLeaveRequest,
  };
}
