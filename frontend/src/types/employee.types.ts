export type EmployeeStatus =
  | 'Active'
  | 'OnLeave'
  | 'Probation'
  | 'Resigned'
  | 'Terminated'
  | 'Inactive';

export type EmploymentType = 'FullTime' | 'PartTime' | 'Contract' | 'Intern';

export type LifecycleAction = 'Confirm' | 'Resign' | 'Terminate' | 'Activate' | 'Deactivate';

export interface EmployeeAddress {
  line1: string;
  line2: string;
  city: string;
  state: string;
  country: string;
  postalCode: string;
}

export interface EmergencyContact {
  name: string;
  relationship: string;
  phone: string;
  email: string;
}

export interface Employee {
  id: number;
  employeeCode: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  personalEmail?: string;
  phone: string;
  dateOfBirth?: string | null;
  gender?: string;
  profileImageUrl?: string;
  address?: EmployeeAddress;
  emergencyContacts?: EmergencyContact[];
  jobTitle: string;
  departmentId: number;
  departmentName: string;
  designationId?: number | null;
  designationTitle?: string | null;
  teamName?: string;
  branch?: string;
  managerId?: number | null;
  managerName?: string | null;
  teamLeaderId?: number | null;
  teamLeaderName?: string | null;
  directReportsCount?: number;
  employmentType?: EmploymentType;
  location: string;
  country?: string;
  payrollCurrency?: string;
  hireDate: string;
  probationEndDate?: string | null;
  confirmationDate?: string | null;
  resignationDate?: string | null;
  terminationDate?: string | null;
  exitReason?: string | null;
  salary: number;
  status: EmployeeStatus;
}

export interface EmployeeFormValues {
  firstName: string;
  lastName: string;
  email: string;
  personalEmail?: string;
  phone: string;
  dateOfBirth?: string | null;
  gender?: string;
  profileImageUrl?: string;
  address?: EmployeeAddress;
  emergencyContacts?: EmergencyContact[];
  jobTitle: string;
  departmentId: number;
  designationId?: number | null;
  teamName?: string;
  branch?: string;
  managerId?: number | null;
  teamLeaderId?: number | null;
  employmentType?: EmploymentType;
  location: string;
  country?: string;
  payrollCurrency?: string;
  hireDate: string;
  probationEndDate?: string | null;
  confirmationDate?: string | null;
  salary: number;
  status: EmployeeStatus;
}

export interface Designation {
  id: number;
  title: string;
  code: string;
  departmentId?: number | null;
  departmentName?: string | null;
  level: number;
  description: string;
  isActive: boolean;
  employeeCount: number;
}

export interface DesignationFormValues {
  title: string;
  code: string;
  departmentId?: number | null;
  level: number;
  description: string;
  isActive: boolean;
}

export interface EmployeeHistoryEntry {
  id: number;
  employeeId: number;
  eventType: string;
  summary: string;
  beforeJson?: string | null;
  afterJson?: string | null;
  actorUserId?: number | null;
  actorEmail: string;
  timestampUtc: string;
}

export interface EmployeeLifecyclePayload {
  action: LifecycleAction;
  effectiveDate?: string;
  reason?: string;
}

export interface PagedEmployeesResult {
  items: Employee[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
