export type UserRole = 'Employee' | 'TeamLeader' | 'Manager' | 'HR' | 'SuperAdmin';

export interface AuthUser {
  id: number;
  fullName: string;
  email: string;
  role: UserRole;
  roleDisplayName?: string;
  employeeId?: number | null;
  departmentId?: number | null;
  isActive?: boolean;
  permissions: string[];
}

export interface LoginFormValues {
  email: string;
  password: string;
  role?: UserRole;
}

export interface SignupFormValues {
  fullName: string;
  email: string;
  password: string;
}

export interface VerifyOtpPayload {
  email: string;
  otp: string;
  role?: UserRole;
}

export interface OtpChallengeResponse {
  requiresOtp: boolean;
  email: string;
  role: UserRole;
  message: string;
}

export interface AuthSessionResponse {
  token: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  refreshTokenExpiresAtUtc: string;
  user: AuthUser;
}

export interface CompanySettings {
  id: number;
  companyName: string;
  legalName: string;
  logoUrl: string;
  contactEmail: string;
  contactPhone: string;
  website: string;
  addressLine1: string;
  addressLine2: string;
  city: string;
  state: string;
  country: string;
  postalCode: string;
  defaultTimezone: string;
  defaultCurrency: string;
  workingDays: string[];
  attendance: {
    allowWebAttendance: boolean;
    allowGpsAttendance: boolean;
    requireGpsForOfficeStaff: boolean;
    defaultGeofenceRadiusMeters: number;
    workStartTime: string;
    workEndTime: string;
    gracePeriodMinutes: number;
    halfDayHoursThreshold: number;
  };
  payroll: {
    defaultPayFrequency: string;
    payDayOfMonth: number;
    overtimeMultiplier: number;
    taxYearStartMonth: number;
  };
}
