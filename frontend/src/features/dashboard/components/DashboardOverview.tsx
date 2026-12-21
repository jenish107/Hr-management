import {
  Building2,
  CalendarClock,
  DollarSign,
  ShieldCheck,
  UserCheck,
  Users,
} from 'lucide-react';
import { Link } from 'react-router-dom';
import { StatCard } from '../../../components/common/StatCard';
import { StatusBadge } from '../../../components/common/StatusBadge';
import { useAuth } from '../../../hooks/useAuth';
import type { DashboardSummary } from '../../../types/dashboard.types';
import { formatCurrency } from '../../../utils/formatDate';

interface DashboardOverviewProps {
  summary: DashboardSummary;
}

export function DashboardOverview({ summary }: DashboardOverviewProps) {
  const { user, hasPermission } = useAuth();
  const canViewPayroll = hasPermission('payroll.view');
  const canViewDepartments = hasPermission('department.view');
  const canViewAllEmployees = hasPermission('employee.view_all');
  const canViewAudit = hasPermission('audit.view');
  const canManageSettings = hasPermission('settings.manage');

  const maxHeadcount = Math.max(
    1,
    ...summary.departmentBreakdown.map((dept) => dept.employeeCount),
  );

  return (
    <div className="stack-lg">
      <div
        className="card"
        style={{
          padding: '14px 18px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: 12,
        }}
      >
        <div>
          <div style={{ fontSize: 15, fontWeight: 600 }}>
            Welcome back, {user?.fullName ?? 'Team Member'}
          </div>
          <div className="muted-text" style={{ fontSize: 12 }}>
            Signed in as <strong>{user?.roleDisplayName ?? user?.role}</strong>
            {canViewAllEmployees
              ? ' · Company-wide visibility'
              : user?.role === 'Manager' || user?.role === 'TeamLeader'
                ? ' · Scoped team & department visibility'
                : ' · Personal self-service workspace'}
          </div>
        </div>
        <div style={{ display: 'flex', gap: 10, fontSize: 12 }}>
          {canManageSettings && (
            <Link to="/settings" style={{ color: 'var(--primary)', textDecoration: 'none', fontWeight: 600 }}>
              Company Settings →
            </Link>
          )}
          {canViewAudit && (
            <Link to="/audit-logs" style={{ color: 'var(--primary)', textDecoration: 'none', fontWeight: 600 }}>
              Audit Logs →
            </Link>
          )}
        </div>
      </div>

      <section className="stats-grid">
        <StatCard
          title="Total Employees"
          value={summary.totalEmployees}
          subtitle={`${summary.activeEmployees} active`}
          icon={<Users size={20} />}
          accent="indigo"
        />
        <StatCard
          title="Present Today"
          value={summary.todayPresentCount}
          subtitle="Checked in or remote"
          icon={<UserCheck size={20} />}
          accent="emerald"
        />
        {canViewDepartments && (
          <StatCard
            title="Departments"
            value={summary.totalDepartments}
            subtitle="Active business units"
            icon={<Building2 size={20} />}
            accent="sky"
          />
        )}
        <StatCard
          title="Pending Leaves"
          value={summary.pendingLeaveRequests}
          subtitle="Awaiting review"
          icon={<CalendarClock size={20} />}
          accent="amber"
        />
        {canViewPayroll ? (
          <StatCard
            title="Annual Payroll"
            value={formatCurrency(summary.totalAnnualPayroll)}
            subtitle="Active & probation staff"
            icon={<DollarSign size={20} />}
            accent="rose"
          />
        ) : (
          <StatCard
            title="Access Scope"
            value={user?.roleDisplayName ?? user?.role ?? 'Employee'}
            subtitle={`${user?.permissions?.length ?? 0} permissions`}
            icon={<ShieldCheck size={20} />}
            accent="sky"
          />
        )}
      </section>

      <section className="two-col-grid">
        {canViewDepartments && (
          <div className="card">
            <div className="card-header">
              <h2>Headcount by Department</h2>
              <span className="muted-text">{summary.totalDepartments} departments</span>
            </div>
            <div className="bar-list">
              {summary.departmentBreakdown.map((dept) => {
                const widthPct = Math.round((dept.employeeCount / maxHeadcount) * 100);
                return (
                  <div key={dept.departmentId} className="bar-item">
                    <div className="bar-meta">
                      <span>
                        <strong>{dept.departmentName}</strong>{' '}
                        <span className="muted-text">({dept.code})</span>
                      </span>
                      <span>
                        {dept.employeeCount} {dept.employeeCount === 1 ? 'person' : 'people'}
                      </span>
                    </div>
                    <div className="bar-track">
                      <div className="bar-fill" style={{ width: `${widthPct}%` }} />
                    </div>
                  </div>
                );
              })}
            </div>
          </div>
        )}

        <div className="card">
          <div className="card-header">
            <h2>{canViewAllEmployees ? 'Recent Leave Requests' : 'My Recent Leave Requests'}</h2>
            <span className="muted-text">Latest submissions</span>
          </div>
          {summary.recentLeaveRequests.length === 0 ? (
            <p className="muted-text">No leave requests submitted yet.</p>
          ) : (
            <div className="compact-list">
              {summary.recentLeaveRequests.map((leave) => (
                <div key={leave.id} className="compact-row">
                  <div>
                    <div className="row-title">{leave.employeeName}</div>
                    <div className="muted-text">
                      {leave.leaveType} · {leave.startDate} to {leave.endDate} ({leave.totalDays}d)
                    </div>
                  </div>
                  <StatusBadge status={leave.status} />
                </div>
              ))}
            </div>
          )}
        </div>
      </section>

      {summary.recentHires.length > 0 && (
        <section className="card">
          <div className="card-header">
            <h2>{canViewAllEmployees ? 'Recent Hires' : 'My Profile Summary'}</h2>
            <span className="muted-text">
              {canViewAllEmployees ? 'Newest team members' : 'Linked employee record'}
            </span>
          </div>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Employee</th>
                  <th>Role</th>
                  <th>Department</th>
                  <th>Hire Date</th>
                  <th>Status</th>
                </tr>
              </thead>
              <tbody>
                {summary.recentHires.map((emp) => (
                  <tr key={emp.id}>
                    <td><code>{emp.employeeCode}</code></td>
                    <td>
                      <div className="row-title">{emp.fullName}</div>
                      <div className="muted-text">{emp.email}</div>
                    </td>
                    <td>{emp.jobTitle}</td>
                    <td>{emp.departmentName}</td>
                    <td>{emp.hireDate}</td>
                    <td><StatusBadge status={emp.status} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}
    </div>
  );
}
