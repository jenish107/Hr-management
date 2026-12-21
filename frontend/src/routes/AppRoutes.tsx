import { Navigate, Route, Routes } from 'react-router-dom';
import { MainLayout } from '../components/layout/MainLayout';
import { HrDataProvider } from '../context/HrDataContext';
import { useAuth } from '../hooks/useAuth';
import { AttendancePage } from '../pages/Attendance';
import { DashboardPage } from '../pages/Dashboard';
import { DepartmentsPage } from '../pages/Departments';
import { EmployeesPage } from '../pages/Employees';
import { LeavesPage } from '../pages/Leaves';
import { LoginPage } from '../pages/Login';
import { NotFoundPage } from '../pages/NotFound';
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
        <Route path="/employees" element={<EmployeesPage />} />
        <Route
          path="/departments"
          element={
            <ProtectedRoute allowedRoles={['HR']}>
              <DepartmentsPage />
            </ProtectedRoute>
          }
        />
        <Route path="/attendance" element={<AttendancePage />} />
        <Route path="/leaves" element={<LeavesPage />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}
