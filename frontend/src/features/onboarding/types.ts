export type OnboardingStatus =
  | 'Draft'
  | 'PendingApproval'
  | 'Approved'
  | 'InProgress'
  | 'Rejected'
  | 'Completed'
  | 'Cancelled';

export type OnboardingTaskCategory = 'HR' | 'IT' | 'Documents' | 'Manager' | 'Orientation';

export type OnboardingTaskStatus = 'Pending' | 'InProgress' | 'Completed';

export interface OnboardingRecord {
  id: number;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  personalEmail: string;
  phone: string;
  dateOfBirth?: string | null;
  jobTitle: string;
  departmentId: number;
  departmentName: string;
  designationId?: number | null;
  managerId?: number | null;
  managerName?: string | null;
  employmentType: 'FullTime' | 'PartTime' | 'Contract' | 'Intern';
  location: string;
  country: string;
  payrollCurrency: string;
  joiningDate: string;
  offeredSalary: number;
  status: OnboardingStatus;
  completionPercent: number;
  approvalInstanceId?: number | null;
  createdEmployeeId?: number | null;
  documentIds: number[];
  notes: string;
  rejectionReason?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  approvedAtUtc?: string | null;
  completedAtUtc?: string | null;
  totalTasks: number;
  completedTasks: number;
}

export interface OnboardingTask {
  id: number;
  onboardingId: number;
  title: string;
  description: string;
  category: OnboardingTaskCategory;
  assignedToEmployeeId?: number | null;
  assignedToName?: string | null;
  dueDate?: string | null;
  status: OnboardingTaskStatus;
  isRequired: boolean;
  linkedDocumentId?: number | null;
  completedAtUtc?: string | null;
}

export interface OnboardingDocument {
  id: number;
  title: string;
  category: string;
  originalFileName: string;
  sizeBytes: number;
  isVerified: boolean;
  uploadedAtUtc: string;
}

export interface OnboardingApprovalInstance {
  id: number;
  workflowNameSnapshot: string;
  status: string;
  currentStepOrder: number;
  createdAtUtc: string;
  completedAtUtc?: string | null;
}

export interface OnboardingApprovalAction {
  id: number;
  stepOrder: number;
  action: string;
  actorEmail: string;
  actorRole: string;
  comment?: string | null;
  timestampUtc: string;
}

export interface OnboardingDetail {
  record: OnboardingRecord;
  tasks: OnboardingTask[];
  documents: OnboardingDocument[];
  approvalInstance?: OnboardingApprovalInstance | null;
  approvalActions: OnboardingApprovalAction[];
}

export interface OnboardingSummary {
  totalRecords: number;
  draftCount: number;
  pendingApprovalCount: number;
  inProgressCount: number;
  completedCount: number;
  upcomingJoinersNext30Days: number;
  averageCompletionPercent: number;
}

export interface CreateOnboardingPayload {
  firstName: string;
  lastName: string;
  email: string;
  personalEmail?: string;
  phone?: string;
  jobTitle: string;
  departmentId: number;
  managerId?: number | null;
  employmentType: 'FullTime' | 'PartTime' | 'Contract' | 'Intern';
  location: string;
  country: string;
  payrollCurrency: string;
  joiningDate: string;
  offeredSalary: number;
  notes?: string;
  seedDefaultChecklist: boolean;
}

export interface CreateOnboardingTaskPayload {
  title: string;
  description?: string;
  category: OnboardingTaskCategory;
  assignedToEmployeeId?: number | null;
  dueDate?: string | null;
  isRequired: boolean;
}

