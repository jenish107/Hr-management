import { useCallback, type ReactNode } from 'react';
import { useAttendance } from '../features/attendance/hooks/useAttendance';
import { useDashboard } from '../features/dashboard/hooks/useDashboard';
import { useDepartments } from '../features/departments/hooks/useDepartments';
import { useEmployees } from '../features/employees/hooks/useEmployees';
import { useLeaves } from '../features/leaves/hooks/useLeaves';
import { useAuth } from '../hooks/useAuth';
import { HrDataContext } from './hrDataContextInstance';

export function HrDataProvider({ children }: { children: ReactNode }) {
  const { hasPermission } = useAuth();
  const canViewDepartments = hasPermission('department.view');

  const dashboard = useDashboard();
  const departments = useDepartments(canViewDepartments);
  const employees = useEmployees();
  const attendance = useAttendance();
  const leaves = useLeaves();

  const { refresh: refreshDashboard } = dashboard;
  const { loadDepartments } = departments;
  const { loadEmployees } = employees;
  const { loadAttendance } = attendance;
  const { loadLeaves } = leaves;

  const refreshAll = useCallback(() => {
    void Promise.all([
      refreshDashboard(),
      canViewDepartments ? loadDepartments() : Promise.resolve(),
      loadEmployees(),
      loadAttendance(),
      loadLeaves(),
    ]);
  }, [canViewDepartments, refreshDashboard, loadDepartments, loadEmployees, loadAttendance, loadLeaves]);

  const pendingLeavesCount =
    dashboard.summary?.pendingLeaveRequests ??
    leaves.leaves.filter((l) => l.status === 'Pending').length;

  return (
    <HrDataContext.Provider
      value={{
        dashboard,
        departments,
        employees,
        attendance,
        leaves,
        refreshAll,
        pendingLeavesCount,
      }}
    >
      {children}
    </HrDataContext.Provider>
  );
}
