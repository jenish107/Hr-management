import {
  Building2,
  CalendarCheck2,
  CalendarClock,
  DollarSign,
  FileSearch,
  LayoutDashboard,
  Settings,
  Shield,
  Users,
} from 'lucide-react';

export interface SidebarNavItem {
  path: string;
  label: string;
  icon: typeof LayoutDashboard;
  requiredPermission?: string;
  anyOfPermissions?: string[];
}

export const SIDEBAR_NAV_ITEMS: SidebarNavItem[] = [
  { path: '/dashboard', label: 'Dashboard', icon: LayoutDashboard },
  { path: '/employees', label: 'Employees', icon: Users, requiredPermission: 'employee.view' },
  {
    path: '/departments',
    label: 'Departments',
    icon: Building2,
    requiredPermission: 'department.view',
  },
  {
    path: '/attendance',
    label: 'Attendance',
    icon: CalendarCheck2,
    requiredPermission: 'attendance.view',
  },
  {
    path: '/leaves',
    label: 'Leave Requests',
    icon: CalendarClock,
    requiredPermission: 'leave.view',
  },
  {
    path: '/payroll',
    label: 'Payroll',
    icon: DollarSign,
    requiredPermission: 'employee.view',
  },
  {
    path: '/admin/access',
    label: 'Access Control',
    icon: Shield,
    anyOfPermissions: ['user.manage', 'role.view'],
  },
  {
    path: '/audit-logs',
    label: 'Audit Logs',
    icon: FileSearch,
    requiredPermission: 'audit.view',
  },
  {
    path: '/settings',
    label: 'Company Settings',
    icon: Settings,
    requiredPermission: 'settings.view',
  },
];
