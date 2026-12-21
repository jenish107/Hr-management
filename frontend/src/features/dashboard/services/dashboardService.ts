import { api } from '../../../services/api';
import type { DashboardSummary } from '../../../types/dashboard.types';

export const dashboardService = {
  getSummary: () => api.get<DashboardSummary>('/api/dashboard'),
};

