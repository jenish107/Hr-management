import { Navigate, Route, Routes } from 'react-router-dom';
import { MainLayout } from '../components/layout/MainLayout';
import { HrDataProvider } from '../context/HrDataContext';
import { useAuth } from '../hooks/useAuth';
import { AccessControlPage } from '../pages/AccessControl';
import { AttendancePage } from '../pages/Attendance';
import { AuditLogsPage } from '../pages/AuditLogs';
import { DashboardPage } from '../pages/Dashboard';
import { DepartmentsPage } from '../pages/Departments';
import { EmployeeProfilePage, EmployeesPage } from '../pages/Employees';
import {
  AnalyticsPage,
  AssetsPage,
  DocumentsPage,
  ExpensesPage,
  NotificationsPage,
  PerformancePage,
  RecruitmentPage,
  TrainingPage,
} from '../pages/Enterprise';
import { LeavesPage } from '../pages/Leaves';
import { LoginPage } from '../pages/Login';
import { HelpdeskDetailPage, HelpdeskPage } from '../pages/Helpdesk';
import { NotFoundPage } from '../pages/NotFound';
import { OffboardingDetailPage, OffboardingPage } from '../pages/Offboarding';
import { OnboardingDetailPage, OnboardingPage } from '../pages/Onboarding';
import { PayrollPage } from '../pages/Payroll';
import { CompanySettingsPage } from '../pages/Settings';
import { ProtectedRoute } from './ProtectedRoute';

function PublicLoginRoute() {
  const { isAuthenticated, isInitializing } = useAuth();
  if (isInitializing) {
    return <div className="state-box">Verifying session...</div>;
  }
  return isAuthenticated ? <Navigate to="/dashboard" replace /> : <LoginPage />;
}

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<PublicLoginRoute />} />

      <Route
        element={
          <ProtectedRoute>
            <HrDataProvider>
              <MainLayout />
            </HrDataProvider>
          </ProtectedRoute>
        }
      >
        <Route path="/" element={<Navigate to="/dashboard" replace />} />
        <Route path="/dashboard" element={<DashboardPage />} />
        <Route
          path="/employees"
          element={
            <ProtectedRoute requiredPermission="employee.view">
              <EmployeesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/employees/:id"
          element={
            <ProtectedRoute requiredPermission="employee.view">
              <EmployeeProfilePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/departments"
          element={
            <ProtectedRoute requiredPermission="department.view">
              <DepartmentsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/attendance"
          element={
            <ProtectedRoute requiredPermission="attendance.view">
              <AttendancePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/leaves"
          element={
            <ProtectedRoute requiredPermission="leave.view">
              <LeavesPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/onboarding"
          element={
            <ProtectedRoute requiredPermission="onboarding.view">
              <OnboardingPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/onboarding/:id"
          element={
            <ProtectedRoute requiredPermission="onboarding.view">
              <OnboardingDetailPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/offboarding"
          element={
            <ProtectedRoute requiredPermission="offboarding.view">
              <OffboardingPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/offboarding/:id"
          element={
            <ProtectedRoute requiredPermission="offboarding.view">
              <OffboardingDetailPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/helpdesk"
          element={
            <ProtectedRoute requiredPermission="helpdesk.view">
              <HelpdeskPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/helpdesk/:id"
          element={
            <ProtectedRoute requiredPermission="helpdesk.view">
              <HelpdeskDetailPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/payroll"
          element={
            <ProtectedRoute requiredPermission="employee.view">
              <PayrollPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/performance"
          element={
            <ProtectedRoute requiredPermission="performance.view">
              <PerformancePage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/recruitment"
          element={
            <ProtectedRoute requiredPermission="recruitment.manage">
              <RecruitmentPage />
            </ProtectedRoute>
          }
        />
        <Route path="/training" element={<TrainingPage />} />
        <Route path="/assets" element={<AssetsPage />} />
        <Route path="/expenses" element={<ExpensesPage />} />
        <Route path="/notifications" element={<NotificationsPage />} />
        <Route path="/documents" element={<DocumentsPage />} />
        <Route
          path="/analytics"
          element={
            <ProtectedRoute requiredPermission="employee.view_all">
              <AnalyticsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/admin/access"
          element={
            <ProtectedRoute anyOfPermissions={['user.manage', 'role.view']}>
              <AccessControlPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/audit-logs"
          element={
            <ProtectedRoute requiredPermission="audit.view">
              <AuditLogsPage />
            </ProtectedRoute>
          }
        />
        <Route
          path="/settings"
          element={
            <ProtectedRoute requiredPermission="settings.view">
              <CompanySettingsPage />
            </ProtectedRoute>
          }
        />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}
