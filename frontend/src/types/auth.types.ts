export type UserRole = 'Employee' | 'HR';

export interface AuthUser {
  id: number;
  fullName: string;
  email: string;
  role: UserRole;
}

export interface LoginFormValues {
  email: string;
  password: string;
  role: UserRole;
}

export interface SignupFormValues {
  fullName: string;
  email: string;
  password: string;
  role: UserRole;
}

export interface VerifyOtpPayload {
  email: string;
  otp: string;
  role: UserRole;
}

export interface OtpChallengeResponse {
  requiresOtp: boolean;
  email: string;
  role: UserRole;
  message: string;
}

export interface AuthSessionResponse {
  token: string;
  user: AuthUser;
}

