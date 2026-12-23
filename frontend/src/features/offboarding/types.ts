export type OffboardingStatus =
  | 'Draft'
  | 'PendingApproval'
  | 'InProgress'
  | 'ClearancePending'
  | 'Completed'
  | 'Rejected'
  | 'Cancelled';

export type OffboardingType = 'Resignation' | 'Termination' | 'Retirement' | 'ContractEnd';

export type OffboardingClearanceCategory = 'IT' | 'Finance' | 'HR' | 'Documents' | 'Manager';

export type OffboardingTaskStatus = 'Pending' | 'InProgress' | 'Completed';

export type SettlementStatus = 'Pending' | 'Calculated' | 'Approved' | 'Paid';

export interface ExitInterviewData {
  overallExperienceRating: number;
  reasonForLeaving: string;
  likesAboutCompany: string;
  areasForImprovement: string;
  wouldRecommendCompany: boolean;
  eligibleForRehire: boolean;
  recordedAtUtc: string;
}

export interface OffboardingRecord {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeCode: string;
  employeeEmail: string;
  departmentName: string;
  jobTitle: string;
  managerName?: string | null;
  type: OffboardingType;
  resignationDate: string;
  lastWorkingDay: string;
  noticePeriodDays: number;
  reason: string;
  notes: string;
  status: OffboardingStatus;
  clearancePercent: number;
  settlementStatus: SettlementStatus;
  finalSettlementAmount: number;
  accountDeactivated: boolean;
  accountDeactivatedAtUtc?: string | null;
  approvalInstanceId?: number | null;
  exitInterview?: ExitInterviewData | null;
  rejectionReason?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  approvedAtUtc?: string | null;
  completedAtUtc?: string | null;
  totalTasks: number;
  completedTasks: number;
}

export interface OffboardingTask {
  id: number;
  offboardingId: number;
  title: string;
  description: string;
  category: OffboardingClearanceCategory;
  assignedToEmployeeId?: number | null;
  assignedToName?: string | null;
  dueDate?: string | null;
  status: OffboardingTaskStatus;
  isRequired: boolean;
  completionNotes?: string | null;
  completedAtUtc?: string | null;
}

export interface OffboardingApprovalInstance {
  id: number;
  workflowNameSnapshot: string;
  status: string;
  currentStepOrder: number;
  createdAtUtc: string;
  completedAtUtc?: string | null;
}

export interface OffboardingApprovalAction {
  id: number;
  stepOrder: number;
  action: string;
  actorEmail: string;
  actorRole: string;
  comment?: string | null;
  timestampUtc: string;
}

export interface OffboardingDetail {
  record: OffboardingRecord;
  tasks: OffboardingTask[];
  approvalInstance?: OffboardingApprovalInstance | null;
  approvalActions: OffboardingApprovalAction[];
}

export interface OffboardingSummary {
  totalRecords: number;
  draftCount: number;
  pendingApprovalCount: number;
  clearancePendingCount: number;
  completedCount: number;
  exitsNext30Days: number;
  averageClearancePercent: number;
}

export interface CreateOffboardingPayload {
  employeeId?: number;
  type: OffboardingType;
  resignationDate: string;
  lastWorkingDay: string;
  noticePeriodDays: number;
  reason: string;
  notes?: string;
  seedDefaultClearance: boolean;
}

export interface CreateOffboardingTaskPayload {
  title: string;
  description?: string;
  category: OffboardingClearanceCategory;
  dueDate?: string | null;
  isRequired: boolean;
}

export interface SaveExitInterviewPayload {
  overallExperienceRating: number;
  reasonForLeaving: string;
  likesAboutCompany: string;
  areasForImprovement: string;
  wouldRecommendCompany: boolean;
  eligibleForRehire: boolean;
}

export interface CompleteOffboardingPayload {
  deactivateAccount: boolean;
  finalSettlementStatus?: SettlementStatus;
  finalSettlementAmount?: number;
}

