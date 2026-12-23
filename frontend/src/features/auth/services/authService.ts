import { api } from '../../../services/api';
import type {
  AuthSessionResponse,
  AuthUser,
  LoginFormValues,
  OtpChallengeResponse,
  SignupFormValues,
  UserRole,
  VerifyOtpPayload,
} from '../../../types/auth.types';

export const authService = {
  login: (payload: LoginFormValues) =>
    api.post<OtpChallengeResponse>('/api/auth/login', payload),
  signup: (payload: SignupFormValues) =>
    api.post<OtpChallengeResponse>('/api/auth/signup', payload),
  verifyOtp: (payload: VerifyOtpPayload) =>
    api.post<AuthSessionResponse>('/api/auth/verify-otp', payload),
  resendOtp: (email: string, role?: UserRole) =>
    api.post<OtpChallengeResponse>('/api/auth/resend-otp', { email, role }),
  logout: (refreshToken: string | null, revokeAllSessions = false) =>
    api.post<{ message: string }>('/api/auth/logout', { refreshToken, revokeAllSessions }),
  me: (signal?: AbortSignal) => api.get<AuthUser>('/api/auth/me', { signal }),
};
