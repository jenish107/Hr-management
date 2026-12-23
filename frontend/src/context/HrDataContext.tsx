import { useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo, type ReactNode } from 'react';
import { useLocation } from 'react-router-dom';
import { useAttendance } from '../features/attendance/hooks/useAttendance';
import { useDashboard } from '../features/dashboard/hooks/useDashboard';
import { useDepartments } from '../features/departments/hooks/useDepartments';
import { useEmployees } from '../features/employees/hooks/useEmployees';
import { useLeaves } from '../features/leaves/hooks/useLeaves';
import { useAuth } from '../hooks/useAuth';
import { HrDataContext } from './hrDataContextInstance';

export function HrDataProvider({ children }: { children: ReactNode }) {
  const { hasPermission } = useAuth();
  const { pathname } = useLocation();
  const queryClient = useQueryClient();

  const canViewDepartments = hasPermission('department.view');

  // Route-scoped data fetching: only fetch slices required by the active page.
  const needsDashboard = pathname === '/' || pathname.startsWith('/dashboard');
  const needsDepartments =
    canViewDepartments &&
    (pathname.startsWith('/departments') || pathname.startsWith('/employees'));
  const needsEmployees =
    pathname.startsWith('/employees') ||
    pathname.startsWith('/attendance') ||
    pathname.startsWith('/leaves');
  const needsAttendance = pathname.startsWith('/attendance');
  const needsLeaves = pathname.startsWith('/leaves');

  const dashboard = useDashboard(needsDashboard);
  const departments = useDepartments(needsDepartments);
  const employees = useEmployees(needsEmployees);
  const attendance = useAttendance(needsAttendance);
  const leaves = useLeaves(needsLeaves);

  // Refresh only currently active queries instead of blindly reloading everything.
  const refreshAll = useCallback(() => {
    void queryClient.invalidateQueries({ refetchType: 'active' });
  }, [queryClient]);

  const pendingLeavesCount =
    dashboard.summary?.pendingLeaveRequests ??
    leaves.leaves.filter((l) => l.status === 'Pending').length;

  const value = useMemo(
    () => ({
      dashboard,
      departments,
      employees,
      attendance,
      leaves,
      refreshAll,
      pendingLeavesCount,
    }),
    [dashboard, departments, employees, attendance, leaves, refreshAll, pendingLeavesCount],
  );

  return <HrDataContext.Provider value={value}>{children}</HrDataContext.Provider>;
}
