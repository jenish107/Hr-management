import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { authService } from '../features/auth';
import {
  clearAuthTokens,
  getStoredRefreshToken,
  getStoredToken,
  setStoredRefreshToken,
  setStoredToken,
} from '../services/api';
import type { AuthSessionResponse, AuthUser } from '../types/auth.types';
import { AuthContext } from './authContextInstance';

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(null);
  const [isInitializing, setIsInitializing] = useState<boolean>(() => Boolean(getStoredToken()));

  useEffect(() => {
    const token = getStoredToken();
    if (!token) return;

    let active = true;
    authService
      .me()
      .then((profile) => {
        if (!active) return;
        setUser(profile);
      })
      .catch(() => {
        if (!active) return;
        clearAuthTokens();
        setUser(null);
      })
      .finally(() => {
        if (active) setIsInitializing(false);
      });

    return () => {
      active = false;
    };
  }, []);

  const hasPermission = useCallback(
    (permission: string) => {
      if (!user) return false;
      if (user.role === 'SuperAdmin') return true;
      return (user.permissions ?? []).includes(permission);
    },
    [user],
  );

  const loginSuccess = useCallback((session: AuthSessionResponse) => {
    setStoredToken(session.token);
    if (session.refreshToken) {
      setStoredRefreshToken(session.refreshToken);
    }
    setUser(session.user);
    setIsInitializing(false);
  }, []);

  const logout = useCallback(() => {
    const refreshToken = getStoredRefreshToken();
    if (getStoredToken()) {
      void authService.logout(refreshToken).catch(() => {
        // Ignore network errors during logout cleanup
      });
    }
    clearAuthTokens();
    setUser(null);
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: Boolean(user),
        isInitializing,
        hasPermission,
        loginSuccess,
        logout,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}
