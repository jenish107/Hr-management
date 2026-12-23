import { QueryClient } from '@tanstack/react-query';
import { ApiError } from '../services/api';

export const STALE_TIMES = {
  /** Rarely changing configuration & RBAC metadata */
  STATIC: 10 * 60 * 1000, // 10 minutes
  /** Standard dashboard, lists, and settings */
  DEFAULT: 5 * 60 * 1000, // 5 minutes
  /** Logs & operational tables */
  MEDIUM: 2 * 60 * 1000, // 2 minutes
  /** Frequently changing data such as notifications & announcements */
  SHORT: 60 * 1000, // 1 minute
} as const;

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: STALE_TIMES.DEFAULT,
      gcTime: 10 * 60 * 1000, // 10 minutes
      refetchOnWindowFocus: false,
      refetchOnReconnect: true,
      retry: (failureCount, error) => {
        if (error instanceof ApiError && [401, 403, 404].includes(error.status)) {
          return false;
        }
        return failureCount < 1;
      },
    },
    mutations: {
      retry: 0,
    },
  },
});

