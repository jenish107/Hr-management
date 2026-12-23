export type HelpdeskCategory =
  | 'Payroll'
  | 'Attendance'
  | 'Leave'
  | 'Documents'
  | 'Benefits'
  | 'ITSupport'
  | 'GeneralHR';

export type HelpdeskPriority = 'Low' | 'Medium' | 'High' | 'Urgent';

export type HelpdeskStatus =
  | 'Open'
  | 'Assigned'
  | 'InProgress'
  | 'WaitingForEmployee'
  | 'Resolved'
  | 'Closed'
  | 'Reopened';

export interface HelpdeskTicket {
  id: number;
  ticketNumber: string;
  employeeId?: number | null;
  createdByUserId: number;
  employeeName: string;
  employeeEmail: string;
  departmentName: string;
  subject: string;
  description: string;
  category: HelpdeskCategory;
  priority: HelpdeskPriority;
  status: HelpdeskStatus;
  assignedToEmployeeId?: number | null;
  assignedToName?: string | null;
  attachmentDocumentIds: number[];
  resolutionSummary?: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
  resolvedAtUtc?: string | null;
  closedAtUtc?: string | null;
  messageCount: number;
}

export interface HelpdeskMessage {
  id: number;
  ticketId: number;
  senderUserId: number;
  senderName: string;
  senderRole: string;
  message: string;
  attachmentDocumentIds: number[];
  isInternalNote: boolean;
  createdAtUtc: string;
}

export interface HelpdeskAttachment {
  id: number;
  title: string;
  category: string;
  originalFileName: string;
  sizeBytes: number;
  uploadedAtUtc: string;
}

export interface HelpdeskDetail {
  ticket: HelpdeskTicket;
  messages: HelpdeskMessage[];
  attachments: HelpdeskAttachment[];
}

export interface HelpdeskSummary {
  totalTickets: number;
  openCount: number;
  inProgressCount: number;
  waitingForEmployeeCount: number;
  resolvedOrClosedCount: number;
  urgentOrHighCount: number;
}

export interface CreateHelpdeskTicketPayload {
  subject: string;
  description: string;
  category: HelpdeskCategory;
  priority: HelpdeskPriority;
}

