import type { Employee } from './employee.types';
import type { LeaveRequest } from './leave.types';

export interface DepartmentHeadcountItem {
  departmentId: number;
  departmentName: string;
  code: string;
  employeeCount: number;
  annualBudget: number;
}

export interface DashboardSummary {
  totalEmployees: number;
  activeEmployees: number;
  totalDepartments: number;
  pendingLeaveRequests: number;
  todayPresentCount: number;
  totalAnnualPayroll: number;
  departmentBreakdown: DepartmentHeadcountItem[];
  recentLeaveRequests: LeaveRequest[];
  recentHires: Employee[];
}

