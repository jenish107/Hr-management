import { useCallback, useEffect, useState } from 'react';
import type {
  CreateLeaveFormValues,
  LeaveRequest,
  LeaveStatus,
} from '../../../types/leave.types';
import { leaveService } from '../services/leaveService';

export function useLeaves() {
  const [leaves, setLeaves] = useState<LeaveRequest[]>([]);
  const [statusFilter, setStatusFilter] = useState<LeaveStatus | ''>('');
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadTick, setReloadTick] = useState(0);

  useEffect(() => {
    let active = true;
    leaveService
      .getAll(statusFilter)
      .then((data) => {
        if (!active) return;
        setLeaves(data);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Failed to load leave requests.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [statusFilter, reloadTick]);

  const loadLeaves = useCallback(async () => {
    setLoading(true);
    setError(null);
    setReloadTick((t) => t + 1);
  }, []);

  const submitLeaveRequest = useCallback(
    async (form: CreateLeaveFormValues) => {
      const created = await leaveService.submit(form);
      await loadLeaves();
      return created;
    },
    [loadLeaves],
  );

  const reviewLeaveRequest = useCallback(
    async (id: number, status: 'Approved' | 'Rejected', reviewerNote?: string) => {
      const updated = await leaveService.review(id, status, reviewerNote);
      await loadLeaves();
      return updated;
    },
    [loadLeaves],
  );

  return {
    leaves,
    statusFilter,
    setStatusFilter,
    loading,
    error,
    loadLeaves,
    submitLeaveRequest,
    reviewLeaveRequest,
  };
}

