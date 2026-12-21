import { useCallback, useEffect, useState, type ReactNode } from 'react';
import { authService } from '../features/auth';
import { getStoredToken, setStoredToken } from '../services/api';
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
        setStoredToken(null);
        setUser(null);
      })
      .finally(() => {
        if (active) setIsInitializing(false);
      });

    return () => {
      active = false;
    };
  }, []);

  const loginSuccess = useCallback((session: AuthSessionResponse) => {
    setStoredToken(session.token);
    setUser(session.user);
    setIsInitializing(false);
  }, []);

  const logout = useCallback(() => {
    setStoredToken(null);
    setUser(null);
  }, []);

  return (
    <AuthContext.Provider
      value={{
        user,
        isAuthenticated: Boolean(user),
        isInitializing,
        loginSuccess,
        logout,
      }}
    >
      {children}
    </AuthContext.Provider>
  );
}
