import type { AttendanceStatus } from '../types/attendance.types';
import type { EmployeeStatus } from '../types/employee.types';
import type { LeaveStatus, LeaveType } from '../types/leave.types';

export const EMPLOYEE_STATUS_OPTIONS: EmployeeStatus[] = [
  'Active',
  'Probation',
  'OnLeave',
  'Resigned',
  'Terminated',
  'Inactive',
];

export const ATTENDANCE_STATUS_OPTIONS: AttendanceStatus[] = [
  'Present',
  'Remote',
  'Late',
  'HalfDay',
  'Absent',
];

export const LEAVE_TYPE_OPTIONS: LeaveType[] = [
  'Annual',
  'Sick',
  'Personal',
  'Parental',
  'Unpaid',
];

export const LEAVE_FILTER_TABS: { label: string; value: LeaveStatus | '' }[] = [
  { label: 'All', value: '' },
  { label: 'Pending', value: 'Pending' },
  { label: 'Approved', value: 'Approved' },
  { label: 'Rejected', value: 'Rejected' },
];

