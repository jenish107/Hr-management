export const queryKeys = {
  auth: {
    me: ['auth', 'me'] as const,
  },
  dashboard: {
    summary: ['dashboard', 'summary'] as const,
  },
  departments: {
    all: ['departments'] as const,
  },
  employees: {
    all: ['employees'] as const,
    list: (params: {
      search?: string;
      departmentId?: string;
      status?: string;
      page?: number;
      pageSize?: number;
    }) => ['employees', 'list', params] as const,
    detail: (id: number) => ['employees', 'detail', id] as const,
    history: (id: number) => ['employees', 'history', id] as const,
    attendance: (id: number) => ['employees', 'attendance', id] as const,
    leaves: (id: number) => ['employees', 'leaves', id] as const,
  },
  designations: {
    all: ['designations'] as const,
    byDept: (departmentId?: number) => ['designations', departmentId ?? 'all'] as const,
  },
  attendance: {
    all: ['attendance'] as const,
    list: (dateRange?: { start?: string; end?: string }) =>
      ['attendance', 'list', dateRange?.start ?? '', dateRange?.end ?? ''] as const,
    offices: ['attendance', 'offices'] as const,
    shifts: ['attendance', 'shifts'] as const,
    corrections: ['attendance', 'corrections'] as const,
  },
  leaves: {
    all: ['leaves'] as const,
    list: (status?: string) => ['leaves', 'list', status ?? ''] as const,
    types: ['leaves', 'types'] as const,
    holidays: ['leaves', 'holidays'] as const,
    balances: (employeeId?: number) => ['leaves', 'balances', employeeId ?? 0] as const,
    workflows: (module: string) => ['workflows', module] as const,
  },
  users: ['users'] as const,
  roles: ['roles'] as const,
  permissions: ['permissions'] as const,
  company: ['company'] as const,
  auditLogs: {
    all: ['audit-logs'] as const,
    list: (params: { module?: string; action?: string; page: number; pageSize: number }) =>
      ['audit-logs', params.page, params.pageSize, params.module ?? '', params.action ?? ''] as const,
  },
  documents: ['documents'] as const,
  notifications: ['notifications'] as const,
  announcements: ['announcements'] as const,
  overview: ['overview'] as const,
  assets: ['assets'] as const,
  expenses: ['expenses'] as const,
  performance: {
    goals: ['performance', 'goals'] as const,
    reviews: ['performance', 'reviews'] as const,
  },
  recruitment: {
    jobs: ['recruitment', 'jobs'] as const,
    candidates: ['recruitment', 'candidates'] as const,
  },
  training: {
    programs: ['training', 'programs'] as const,
  },
  payroll: {
    runs: ['payroll', 'runs'] as const,
    myPayslips: ['payroll', 'my-payslips'] as const,
    rules: ['payroll', 'rules'] as const,
    exchangeRates: ['payroll', 'exchange-rates'] as const,
  },
  onboarding: {
    all: ['onboarding'] as const,
    summary: ['onboarding', 'summary'] as const,
    list: (params: { status?: string; search?: string }) => ['onboarding', 'list', params] as const,
    detail: (id: number) => ['onboarding', 'detail', id] as const,
  },
  offboarding: {
    all: ['offboarding'] as const,
    summary: ['offboarding', 'summary'] as const,
    list: (params: { status?: string; search?: string }) => ['offboarding', 'list', params] as const,
    detail: (id: number) => ['offboarding', 'detail', id] as const,
  },
  helpdesk: {
    all: ['helpdesk'] as const,
    summary: ['helpdesk', 'summary'] as const,
    list: (params: { status?: string; category?: string; priority?: string; search?: string }) =>
      ['helpdesk', 'list', params] as const,
    detail: (id: number) => ['helpdesk', 'detail', id] as const,
  },
} as const;

