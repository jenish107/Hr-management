import { createContext } from 'react';
import type { useAttendance } from '../features/attendance/hooks/useAttendance';
import type { useDashboard } from '../features/dashboard/hooks/useDashboard';
import type { useDepartments } from '../features/departments/hooks/useDepartments';
import type { useEmployees } from '../features/employees/hooks/useEmployees';
import type { useLeaves } from '../features/leaves/hooks/useLeaves';

export interface HrDataContextValue {
  dashboard: ReturnType<typeof useDashboard>;
  departments: ReturnType<typeof useDepartments>;
  employees: ReturnType<typeof useEmployees>;
  attendance: ReturnType<typeof useAttendance>;
  leaves: ReturnType<typeof useLeaves>;
  refreshAll: () => void;
  pendingLeavesCount: number;
}

export const HrDataContext = createContext<HrDataContextValue | null>(null);

