import { lazy, Suspense } from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import { FullScreenLoader, PageLoader } from '../components/common/Loading';
import { MainLayout } from '../components/layout/MainLayout';
import { HrDataProvider } from '../context/HrDataContext';
import { useAuth } from '../hooks/useAuth';
import { LoginPage } from '../pages/Login';
import { ProtectedRoute } from './ProtectedRoute';

// Lazy-load authenticated route pages to split the bundle and speed up initial load.
const DashboardPage = lazy(() => import('../pages/Dashboard').then((m) => ({ default: m.DashboardPage })));
const EmployeesPage = lazy(() => import('../pages/Employees').then((m) => ({ default: m.EmployeesPage })));
const EmployeeProfilePage = lazy(() => import('../pages/Employees').then((m) => ({ default: m.EmployeeProfilePage })));
const DepartmentsPage = lazy(() => import('../pages/Departments').then((m) => ({ default: m.DepartmentsPage })));
const AttendancePage = lazy(() => import('../pages/Attendance').then((m) => ({ default: m.AttendancePage })));
const LeavesPage = lazy(() => import('../pages/Leaves').then((m) => ({ default: m.LeavesPage })));
const OnboardingPage = lazy(() => import('../pages/Onboarding').then((m) => ({ default: m.OnboardingPage })));
const OnboardingDetailPage = lazy(() => import('../pages/Onboarding').then((m) => ({ default: m.OnboardingDetailPage })));
const OffboardingPage = lazy(() => import('../pages/Offboarding').then((m) => ({ default: m.OffboardingPage })));
const OffboardingDetailPage = lazy(() => import('../pages/Offboarding').then((m) => ({ default: m.OffboardingDetailPage })));
const HelpdeskPage = lazy(() => import('../pages/Helpdesk').then((m) => ({ default: m.HelpdeskPage })));
const HelpdeskDetailPage = lazy(() => import('../pages/Helpdesk').then((m) => ({ default: m.HelpdeskDetailPage })));
const PayrollPage = lazy(() => import('../pages/Payroll').then((m) => ({ default: m.PayrollPage })));
const PerformancePage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.PerformancePage })));
const RecruitmentPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.RecruitmentPage })));
const TrainingPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.TrainingPage })));
const AssetsPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.AssetsPage })));
const ExpensesPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.ExpensesPage })));
const NotificationsPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.NotificationsPage })));
const DocumentsPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.DocumentsPage })));
const AnalyticsPage = lazy(() => import('../pages/Enterprise').then((m) => ({ default: m.AnalyticsPage })));
const AccessControlPage = lazy(() => import('../pages/AccessControl').then((m) => ({ default: m.AccessControlPage })));
const AuditLogsPage = lazy(() => import('../pages/AuditLogs').then((m) => ({ default: m.AuditLogsPage })));
const CompanySettingsPage = lazy(() => import('../pages/Settings').then((m) => ({ default: m.CompanySettingsPage })));
const NotFoundPage = lazy(() => import('../pages/NotFound').then((m) => ({ default: m.NotFoundPage })));

function PublicLoginRoute() {
  const { isAuthenticated, isInitializing } = useAuth();
  if (isInitializing) {
    return <FullScreenLoader label="Verifying session..." />;
  }
  return isAuthenticated ? <Navigate to="/dashboard" replace /> : <LoginPage />;
}

export function AppRoutes() {
  return (
    <Suspense fallback={<PageLoader label="Loading page..." />}>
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
    </Suspense>
  );
}
