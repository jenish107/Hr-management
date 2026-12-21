export type AttendanceStatus = 'Present' | 'Remote' | 'Late' | 'HalfDay' | 'Absent';

export type AttendanceMethod = 'Web' | 'GPS' | 'Remote' | 'Manual';

export type GpsVerificationStatus =
  | 'NotRequired'
  | 'Verified'
  | 'OutsideGeofence'
  | 'InaccurateLocation'
  | 'PermissionDenied';

export interface AttendanceBreak {
  label: string;
  startUtc: string;
  endUtc?: string | null;
  durationMinutes: number;
}

export interface AttendanceLocationSnapshot {
  latitude?: number | null;
  longitude?: number | null;
  accuracyMeters?: number | null;
  distanceMeters?: number | null;
  officeLocationId?: number | null;
  officeName?: string | null;
  verificationStatus: GpsVerificationStatus;
  verifiedAtUtc?: string | null;
  failureReason?: string | null;
}

export interface AttendanceRecord {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeCode: string;
  departmentName: string;
  date: string;
  checkInTime: string | null;
  checkOutTime: string | null;
  checkInUtc?: string | null;
  checkOutUtc?: string | null;
  timezone?: string;
  method?: AttendanceMethod;
  shiftId?: number | null;
  shiftName?: string | null;
  breaks?: AttendanceBreak[];
  totalBreakMinutes?: number;
  workedMinutes?: number;
  overtimeMinutes?: number;
  isLate?: boolean;
  lateByMinutes?: number;
  checkInLocation?: AttendanceLocationSnapshot | null;
  checkOutLocation?: AttendanceLocationSnapshot | null;
  status: AttendanceStatus;
  notes: string;
}

export interface AttendanceFormValues {
  employeeId: number;
  date: string;
  checkInTime: string;
  checkOutTime: string;
  status: AttendanceStatus;
  notes: string;
}

export interface OfficeLocation {
  id: number;
  name: string;
  address: string;
  latitude: number;
  longitude: number;
  geofenceRadiusMeters: number;
  maxAccuracyMeters: number;
  allowWebAttendance: boolean;
  allowGpsAttendance: boolean;
  allowRemoteAttendance: boolean;
  isActive: boolean;
}

export interface ShiftDefinition {
  id: number;
  name: string;
  code: string;
  startTime: string;
  endTime: string;
  isOvernight: boolean;
  isFlexible: boolean;
  gracePeriodMinutes: number;
  halfDayHoursThreshold: number;
  fullDayHours: number;
  departmentId?: number | null;
  teamName?: string;
  isDefault: boolean;
  isActive: boolean;
}

export type CorrectionStatus = 'Pending' | 'Approved' | 'Rejected';

export interface AttendanceCorrection {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeCode: string;
  departmentName: string;
  date: string;
  requestedCheckInTime?: string | null;
  requestedCheckOutTime?: string | null;
  requestedStatus: AttendanceStatus;
  reason: string;
  supportingDocumentUrl?: string | null;
  status: CorrectionStatus;
  reviewedByName?: string | null;
  reviewerComment?: string | null;
  createdAtUtc: string;
}

export interface CheckInOutPayload {
  method: AttendanceMethod;
  officeLocationId?: number | null;
  latitude?: number | null;
  longitude?: number | null;
  accuracyMeters?: number | null;
  permissionDenied?: boolean;
  notes?: string;
}
