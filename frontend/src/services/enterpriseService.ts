import { api } from './api';

export interface DocItem {
  id: number;
  title: string;
  category: string;
  originalFileName: string;
  sizeBytes: number;
  isVerified: boolean;
  uploadedAtUtc: string;
}

export interface NotifItem {
  id: number;
  title: string;
  message: string;
  category: string;
  isRead: boolean;
  createdAtUtc: string;
}

export interface AnnouncementItem {
  id: number;
  title: string;
  content: string;
  createdByName: string;
  createdAtUtc: string;
}

export interface AnalyticsOverviewData {
  totalEmployees: number;
  activeEmployees: number;
  onLeaveEmployees: number;
  probationEmployees: number;
  totalDepartments: number;
  todayPresentCount: number;
  pendingLeavesCount: number;
  approvedLeavesCount: number;
  totalAnnualPayroll: number | null;
  openJobsCount: number;
  totalCandidatesCount: number;
  trainingProgramsCount: number;
  completedTrainingsCount: number;
  totalAssetsCount: number;
  assignedAssetsCount: number;
  pendingExpensesCount: number;
  approvedExpensesTotal: number;
  departmentDistribution: {
    departmentId: number;
    departmentName: string;
    code: string;
    employeeCount: number;
  }[];
  recruitmentPipeline: Record<string, number>;
}

export interface AssetItem {
  id: number;
  name: string;
  category: string;
  serialNumber: string;
  purchasePrice: number;
  status: string;
  assignedToName?: string | null;
}

export interface ExpenseItem {
  id: number;
  employeeName: string;
  category: string;
  amount: number;
  currency: string;
  description: string;
  status: string;
}

export interface GoalItem {
  id: number;
  employeeId: number;
  title: string;
  period: string;
  progressPercent: number;
  status: string;
}

export interface ReviewItem {
  id: number;
  employeeName: string;
  cycle: string;
  rating: number;
  managerFeedback: string;
  status: string;
}

export interface JobItem {
  id: number;
  title: string;
  departmentName: string;
  location: string;
  openPositions: number;
  status: string;
}

export interface CandidateItem {
  id: number;
  jobOpeningId: number;
  fullName: string;
  email: string;
  stage: string;
}

export interface TrainingProgramItem {
  id: number;
  title: string;
  category: string;
  trainerName: string;
  durationHours: number;
  status: string;
}

export const enterpriseService = {
  getDocuments: (signal?: AbortSignal) => api.get<DocItem[]>('/api/documents', { signal }),
  uploadDocument: (formData: FormData) => api.post<DocItem>('/api/documents/upload', formData),

  getNotificationsOverview: (signal?: AbortSignal) =>
    api.get<{ unreadCount: number; items: NotifItem[]; announcements: AnnouncementItem[] }>(
      '/api/notifications/overview',
      { signal },
    ),
  getNotifications: (signal?: AbortSignal) =>
    api.get<{ unreadCount: number; items: NotifItem[] }>('/api/notifications', { signal }),
  markAllNotificationsRead: () => api.post<void>('/api/notifications/read-all', {}),
  getAnnouncements: (signal?: AbortSignal) =>
    api.get<AnnouncementItem[]>('/api/notifications/announcements', { signal }),
  postAnnouncement: (payload: { title: string; content: string; audience: string }) =>
    api.post<AnnouncementItem>('/api/notifications/announcements', payload),

  getAnalyticsOverview: (signal?: AbortSignal) =>
    api.get<AnalyticsOverviewData>('/api/analytics/overview', { signal }),

  getAssets: (signal?: AbortSignal) => api.get<AssetItem[]>('/api/assets', { signal }),
  createAsset: (payload: {
    name: string;
    serialNumber: string;
    category: string;
    purchasePrice: number;
    status: string;
  }) => api.post<AssetItem>('/api/assets', payload),
  assignAsset: (id: number, employeeId: number, employeeName: string, notes = '') => {
    const params = new URLSearchParams({
      employeeId: String(employeeId),
      employeeName,
      notes,
    });
    return api.post<AssetItem>(`/api/assets/${id}/assign?${params.toString()}`, {});
  },
  returnAsset: (id: number) => api.post<AssetItem>(`/api/assets/${id}/return`, {}),

  getExpenses: (signal?: AbortSignal) => api.get<ExpenseItem[]>('/api/expenses', { signal }),
  createExpense: (payload: {
    employeeId: number;
    employeeName: string;
    category: string;
    amount: number;
    currency: string;
    description: string;
  }) => api.post<ExpenseItem>('/api/expenses', payload),
  reviewExpense: (id: number, status: 'Approved' | 'Rejected') =>
    api.patch<ExpenseItem>(`/api/expenses/${id}/review?status=${status}`, {}),

  getPerformanceOverview: (signal?: AbortSignal) =>
    api.get<{ goals: GoalItem[]; reviews: ReviewItem[] }>('/api/performance/overview', { signal }),
  getGoals: (signal?: AbortSignal) => api.get<GoalItem[]>('/api/performance/goals', { signal }),
  getReviews: (signal?: AbortSignal) =>
    api.get<ReviewItem[]>('/api/performance/reviews', { signal }),
  createGoal: (payload: {
    employeeId: number;
    title: string;
    period: string;
    progressPercent: number;
    status: string;
  }) => api.post<GoalItem>('/api/performance/goals', payload),

  getRecruitmentOverview: (signal?: AbortSignal) =>
    api.get<{ jobs: JobItem[]; candidates: CandidateItem[] }>('/api/recruitment/overview', {
      signal,
    }),
  getJobs: (signal?: AbortSignal) => api.get<JobItem[]>('/api/recruitment/jobs', { signal }),
  getCandidates: (signal?: AbortSignal) =>
    api.get<CandidateItem[]>('/api/recruitment/candidates', { signal }),
  createJob: (payload: {
    title: string;
    departmentName: string;
    location: string;
    openPositions: number;
    status: string;
  }) => api.post<JobItem>('/api/recruitment/jobs', payload),
  updateCandidateStage: (id: number, stage: string) =>
    api.patch<CandidateItem>(`/api/recruitment/candidates/${id}/stage?stage=${stage}`, {}),

  getTrainingPrograms: (signal?: AbortSignal) =>
    api.get<TrainingProgramItem[]>('/api/training/programs', { signal }),
  createTrainingProgram: (payload: {
    title: string;
    trainerName: string;
    category: string;
    durationHours: number;
    status: string;
  }) => api.post<TrainingProgramItem>('/api/training/programs', payload),
};

