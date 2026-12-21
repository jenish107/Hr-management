import { createContext } from 'react';
import type { AuthSessionResponse, AuthUser } from '../types/auth.types';

export interface AuthContextValue {
  user: AuthUser | null;
  isAuthenticated: boolean;
  isInitializing: boolean;
  hasPermission: (permission: string) => boolean;
  loginSuccess: (session: AuthSessionResponse) => void;
  logout: () => void;
}

export const AuthContext = createContext<AuthContextValue | null>(null);
