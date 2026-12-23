import {
  BarChart3,
  Bell,
  Briefcase,
  Building2,
  CalendarCheck2,
  CalendarClock,
  DollarSign,
  FileSearch,
  FileText,
  GraduationCap,
  Laptop,
  LayoutDashboard,
  LifeBuoy,
  LogOut,
  Receipt,
  Settings,
  Shield,
  Target,
  UserPlus,
  Users,
} from 'lucide-react';

export type NavGroup = 'Overview' | 'Workforce' | 'Talent & Pay' | 'Operations' | 'Administration';

export interface SidebarNavItem {
  path: string;
  label: string;
  icon: typeof LayoutDashboard;
  group: NavGroup;
  requiredPermission?: string;
  anyOfPermissions?: string[];
}

export const SIDEBAR_NAV_GROUPS: NavGroup[] = [
  'Overview',
  'Workforce',
  'Talent & Pay',
  'Operations',
  'Administration',
];

export const SIDEBAR_NAV_ITEMS: SidebarNavItem[] = [
  { path: '/dashboard', label: 'Dashboard', icon: LayoutDashboard, group: 'Overview' },

  {
    path: '/employees',
    label: 'Employees',
    icon: Users,
    group: 'Workforce',
    requiredPermission: 'employee.view',
  },
  {
    path: '/departments',
    label: 'Departments',
    icon: Building2,
    group: 'Workforce',
    requiredPermission: 'department.view',
  },
  {
    path: '/attendance',
    label: 'Attendance',
    icon: CalendarCheck2,
    group: 'Workforce',
    requiredPermission: 'attendance.view',
  },
  {
    path: '/leaves',
    label: 'Leave Requests',
    icon: CalendarClock,
    group: 'Workforce',
    requiredPermission: 'leave.view',
  },
  {
    path: '/onboarding',
    label: 'Onboarding',
    icon: UserPlus,
    group: 'Workforce',
    requiredPermission: 'onboarding.view',
  },
  {
    path: '/offboarding',
    label: 'Offboarding',
    icon: LogOut,
    group: 'Workforce',
    requiredPermission: 'offboarding.view',
  },
  {
    path: '/helpdesk',
    label: 'HR Helpdesk',
    icon: LifeBuoy,
    group: 'Workforce',
    requiredPermission: 'helpdesk.view',
  },

  {
    path: '/payroll',
    label: 'Payroll',
    icon: DollarSign,
    group: 'Talent & Pay',
    requiredPermission: 'employee.view',
  },
  {
    path: '/performance',
    label: 'Performance',
    icon: Target,
    group: 'Talent & Pay',
    requiredPermission: 'performance.view',
  },
  {
    path: '/recruitment',
    label: 'Recruitment',
    icon: Briefcase,
    group: 'Talent & Pay',
    requiredPermission: 'recruitment.manage',
  },
  {
    path: '/training',
    label: 'Training',
    icon: GraduationCap,
    group: 'Talent & Pay',
  },

  { path: '/assets', label: 'Assets', icon: Laptop, group: 'Operations' },
  { path: '/expenses', label: 'Expenses', icon: Receipt, group: 'Operations' },
  { path: '/documents', label: 'Documents', icon: FileText, group: 'Operations' },
  { path: '/notifications', label: 'Notifications', icon: Bell, group: 'Operations' },
  {
    path: '/analytics',
    label: 'HR Analytics',
    icon: BarChart3,
    group: 'Operations',
    requiredPermission: 'employee.view_all',
  },

  {
    path: '/admin/access',
    label: 'Access Control',
    icon: Shield,
    group: 'Administration',
    anyOfPermissions: ['user.manage', 'role.view'],
  },
  {
    path: '/audit-logs',
    label: 'Audit Logs',
    icon: FileSearch,
    group: 'Administration',
    requiredPermission: 'audit.view',
  },
  {
    path: '/settings',
    label: 'Company Settings',
    icon: Settings,
    group: 'Administration',
    requiredPermission: 'settings.view',
  },
];
