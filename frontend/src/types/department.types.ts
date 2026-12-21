export interface Department {
  id: number;
  name: string;
  code: string;
  description: string;
  managerName: string;
  annualBudget: number;
  employeeCount: number;
}

export interface DepartmentFormValues {
  name: string;
  code: string;
  description: string;
  managerName: string;
  annualBudget: number;
}

