import { useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback } from 'react';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import { dashboardService } from '../services/dashboardService';

export function useDashboard(enabled = true) {
  const queryClient = useQueryClient();

  const query = useQuery({
    queryKey: queryKeys.dashboard.summary,
    queryFn: ({ signal }) => dashboardService.getSummary(signal),
    enabled,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const refresh = useCallback(async () => {
    await queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
  }, [queryClient]);

  return {
    summary: query.data ?? null,
    loading: query.isPending && enabled,
    error: query.error instanceof Error ? query.error.message : null,
    refresh,
  };
}
