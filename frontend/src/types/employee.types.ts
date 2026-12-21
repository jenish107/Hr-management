export type EmployeeStatus = 'Active' | 'OnLeave' | 'Probation' | 'Inactive';

export interface Employee {
  id: number;
  employeeCode: string;
  firstName: string;
  lastName: string;
  fullName: string;
  email: string;
  phone: string;
  jobTitle: string;
  departmentId: number;
  departmentName: string;
  location: string;
  hireDate: string;
  salary: number;
  status: EmployeeStatus;
}

export interface EmployeeFormValues {
  firstName: string;
  lastName: string;
  email: string;
  phone: string;
  jobTitle: string;
  departmentId: number;
  location: string;
  hireDate: string;
  salary: number;
  status: EmployeeStatus;
}

export interface PagedEmployeesResult {
  items: Employee[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}
