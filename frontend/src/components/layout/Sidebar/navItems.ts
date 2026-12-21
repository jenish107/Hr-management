import {
  Building2,
  CalendarCheck2,
  CalendarClock,
  LayoutDashboard,
  Users,
} from 'lucide-react';

export const SIDEBAR_NAV_ITEMS = [
  { path: '/dashboard', label: 'Dashboard', icon: LayoutDashboard },
  { path: '/employees', label: 'Employees', icon: Users },
  { path: '/departments', label: 'Departments', icon: Building2 },
  { path: '/attendance', label: 'Attendance', icon: CalendarCheck2 },
  { path: '/leaves', label: 'Leave Requests', icon: CalendarClock },
] as const;

