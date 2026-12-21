import type { ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { useAuth } from '../hooks/useAuth';
import type { UserRole } from '../types/auth.types';

interface ProtectedRouteProps {
  allowedRoles?: UserRole[];
  requiredPermission?: string;
  anyOfPermissions?: string[];
  children: ReactNode;
}

export function ProtectedRoute({
  allowedRoles,
  requiredPermission,
  anyOfPermissions,
  children,
}: ProtectedRouteProps) {
  const { user, isAuthenticated, isInitializing, hasPermission } = useAuth();

  if (isInitializing) {
    return <div className="state-box">Verifying session...</div>;
  }

  if (!isAuthenticated || !user) {
    return <Navigate to="/login" replace />;
  }

  if (allowedRoles && !allowedRoles.includes(user.role)) {
    return <Navigate to="/dashboard" replace />;
  }

  if (requiredPermission && !hasPermission(requiredPermission)) {
    return <Navigate to="/dashboard" replace />;
  }

  if (anyOfPermissions && !anyOfPermissions.some((p) => hasPermission(p))) {
    return <Navigate to="/dashboard" replace />;
  }

  return <>{children}</>;
}
