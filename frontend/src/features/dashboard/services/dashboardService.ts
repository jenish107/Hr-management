import { api } from '../../../services/api';
import type { DashboardSummary } from '../../../types/dashboard.types';

export const dashboardService = {
  getSummary: (signal?: AbortSignal) =>
    api.get<DashboardSummary>('/api/dashboard', { signal }),
};

