export type AttendanceStatus = 'Present' | 'Remote' | 'Late' | 'HalfDay' | 'Absent';

export interface AttendanceRecord {
  id: number;
  employeeId: number;
  employeeName: string;
  employeeCode: string;
  departmentName: string;
  date: string;
  checkInTime: string | null;
  checkOutTime: string | null;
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

