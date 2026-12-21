import {
  ArrowRight,
  Building2,
  CalendarCheck2,
  CalendarClock,
  DollarSign,
  FileSearch,
  Settings,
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

function getInitials(name: string): string {
  const parts = name.trim().split(/\s+/).filter(Boolean);
  if (parts.length === 0) return '?';
  if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
  return `${parts[0][0]}${parts[parts.length - 1][0]}`.toUpperCase();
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

  const attendanceRate =
    summary.activeEmployees > 0
      ? Math.round((summary.todayPresentCount / summary.activeEmployees) * 100)
      : 0;

  const activeRate =
    summary.totalEmployees > 0
      ? Math.round((summary.activeEmployees / summary.totalEmployees) * 100)
      : 0;

  // SVG donut geometry for today's attendance snapshot
  const radius = 52;
  const circumference = 2 * Math.PI * radius;
  const presentArc = (Math.min(100, attendanceRate) / 100) * circumference;

  // SVG bar chart geometry for department distribution
  const chartBars = summary.departmentBreakdown.slice(0, 8);
  const svgW = 540;
  const svgH = 190;
  const padBottom = 34;
  const padTop = 18;
  const plotH = svgH - padBottom - padTop;
  const slotW = chartBars.length > 0 ? svgW / chartBars.length : svgW;
  const barW = Math.min(44, Math.max(18, slotW * 0.54));

  return (
    <div className="stack-lg">
      {/* Welcome Banner & Quick Actions */}
      <section className="welcome-banner">
        <div>
          <h2 className="welcome-title">
            Welcome back, {user?.fullName ?? 'Team Member'}
          </h2>
          <p className="welcome-subtitle">
            Signed in as <strong>{user?.roleDisplayName ?? user?.role}</strong>
            {canViewAllEmployees
              ? ' · Company-wide visibility'
              : user?.role === 'Manager' || user?.role === 'TeamLeader'
                ? ' · Scoped team & department visibility'
                : ' · Personal self-service workspace'}
          </p>
        </div>

        <div className="quick-links-row">
          <Link to="/attendance" className="quick-link-chip">
            <CalendarCheck2 size={14} aria-hidden="true" />
            <span>Attendance</span>
          </Link>
          <Link to="/leaves" className="quick-link-chip">
            <CalendarClock size={14} aria-hidden="true" />
            <span>Leaves</span>
          </Link>
          {canManageSettings && (
            <Link to="/settings" className="quick-link-chip">
              <Settings size={14} aria-hidden="true" />
              <span>Settings</span>
            </Link>
          )}
          {canViewAudit && (
            <Link to="/audit-logs" className="quick-link-chip">
              <FileSearch size={14} aria-hidden="true" />
              <span>Audit Logs</span>
            </Link>
          )}
        </div>
      </section>

      {/* Executive KPI Grid */}
      <section className="stats-grid" aria-label="Key Workforce Metrics">
        <StatCard
          title="Total Employees"
          value={summary.totalEmployees.toLocaleString()}
          subtitle={`${summary.activeEmployees.toLocaleString()} active (${activeRate}%)`}
          icon={<Users size={20} />}
          accent="indigo"
        />
        <StatCard
          title="Present Today"
          value={summary.todayPresentCount.toLocaleString()}
          subtitle={`${attendanceRate}% of active staff`}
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

      {/* Analytics Row: Headcount Chart + Attendance Ring */}
      <section className="dashboard-split">
        {canViewDepartments ? (
          <div className="card">
            <div className="card-header">
              <div>
                <h2>Headcount by Department</h2>
                <span className="muted-text">
                  Distribution across {summary.totalDepartments} departments
                </span>
              </div>
              <Link
                to="/departments"
                className="quick-link-chip"
                style={{ padding: '5px 10px', fontSize: 12 }}
              >
                <span>View All</span>
                <ArrowRight size={13} aria-hidden="true" />
              </Link>
            </div>

            {chartBars.length === 0 ? (
              <p className="muted-text">No departments configured yet.</p>
            ) : (
              <div className="chart-box">
                <svg
                  viewBox={`0 0 ${svgW} ${svgH}`}
                  width="100%"
                  style={{ display: 'block', minWidth: 320, maxHeight: 220 }}
                  role="img"
                  aria-label="Bar chart showing employee headcount by department"
                >
                  {[0, 0.25, 0.5, 0.75, 1].map((t) => {
                    const y = padTop + plotH * (1 - t);
                    return (
                      <line
                        key={t}
                        x1={8}
                        y1={y}
                        x2={svgW - 8}
                        y2={y}
                        stroke="var(--border-subtle)"
                        strokeWidth={1}
                        strokeDasharray={t === 0 ? undefined : '4 4'}
                      />
                    );
                  })}

                  {chartBars.map((dept, idx) => {
                    const barH = Math.max(4, (dept.employeeCount / maxHeadcount) * plotH);
                    const x = idx * slotW + (slotW - barW) / 2;
                    const y = padTop + plotH - barH;
                    const fill =
                      idx % 2 === 0 ? 'var(--primary)' : 'var(--accent-indigo)';
                    return (
                      <g key={dept.departmentId}>
                        <title>
                          {dept.departmentName}: {dept.employeeCount}{' '}
                          {dept.employeeCount === 1 ? 'employee' : 'employees'}
                        </title>
                        <rect
                          x={x}
                          y={y}
                          width={barW}
                          height={barH}
                          rx={6}
                          fill={fill}
                          opacity={0.92}
                        />
                        <text
                          x={x + barW / 2}
                          y={Math.max(12, y - 5)}
                          textAnchor="middle"
                          fontSize="11"
                          fontWeight="700"
                          fill="var(--text-secondary)"
                        >
                          {dept.employeeCount}
                        </text>
                        <text
                          x={x + barW / 2}
                          y={svgH - 12}
                          textAnchor="middle"
                          fontSize="11"
                          fontWeight="600"
                          fill="var(--text-muted)"
                        >
                          {dept.code}
                        </text>
                      </g>
                    );
                  })}
                </svg>
              </div>
            )}
          </div>
        ) : (
          <div className="card">
            <div className="card-header">
              <h2>Attendance Snapshot</h2>
              <span className="muted-text">Today&apos;s check-in rate</span>
            </div>
            <div className="bar-list">
              <div className="bar-item">
                <div className="bar-meta">
                  <span>Active Employees</span>
                  <strong>
                    {summary.activeEmployees} / {summary.totalEmployees}
                  </strong>
                </div>
                <div className="bar-track">
                  <div className="bar-fill bar-fill--indigo" style={{ width: `${activeRate}%` }} />
                </div>
              </div>
              <div className="bar-item">
                <div className="bar-meta">
                  <span>Present Today</span>
                  <strong>
                    {summary.todayPresentCount} ({attendanceRate}%)
                  </strong>
                </div>
                <div className="bar-track">
                  <div
                    className="bar-fill bar-fill--emerald"
                    style={{ width: `${attendanceRate}%` }}
                  />
                </div>
              </div>
            </div>
          </div>
        )}

        {/* Today's Attendance Overview Donut */}
        <div className="card" style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          <div className="card-header" style={{ marginBottom: 0 }}>
            <div>
              <h2>Attendance Overview</h2>
              <span className="muted-text">Today&apos;s workforce presence</span>
            </div>
          </div>

          <div
            style={{
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              gap: 24,
              flexWrap: 'wrap',
              padding: '8px 0',
              flex: 1,
            }}
          >
            <svg
              width={136}
              height={136}
              viewBox="0 0 136 136"
              role="img"
              aria-label={`Attendance rate is ${attendanceRate} percent today`}
            >
              <circle
                cx={68}
                cy={68}
                r={radius}
                fill="none"
                stroke="var(--surface-muted)"
                strokeWidth={14}
              />
              <circle
                cx={68}
                cy={68}
                r={radius}
                fill="none"
                stroke="var(--success)"
                strokeWidth={14}
                strokeLinecap="round"
                strokeDasharray={`${presentArc} ${circumference}`}
                transform="rotate(-90 68 68)"
              />
              <text
                x={68}
                y={64}
                textAnchor="middle"
                fontSize="24"
                fontWeight="800"
                fill="var(--text)"
              >
                {attendanceRate}%
              </text>
              <text
                x={68}
                y={82}
                textAnchor="middle"
                fontSize="11"
                fontWeight="600"
                fill="var(--text-muted)"
              >
                Present
              </text>
            </svg>

            <div style={{ display: 'flex', flexDirection: 'column', gap: 10, minWidth: 135 }}>
              <div className="legend-item">
                <span className="legend-dot" style={{ background: 'var(--success)' }} />
                <div>
                  <div className="row-title">{summary.todayPresentCount} Present</div>
                  <div className="muted-text">Checked in / remote</div>
                </div>
              </div>
              <div className="legend-item">
                <span className="legend-dot" style={{ background: 'var(--warning)' }} />
                <div>
                  <div className="row-title">{summary.pendingLeaveRequests} Pending</div>
                  <div className="muted-text">Leave requests</div>
                </div>
              </div>
              <div className="legend-item">
                <span className="legend-dot" style={{ background: 'var(--primary)' }} />
                <div>
                  <div className="row-title">{summary.activeEmployees} Active</div>
                  <div className="muted-text">Total active staff</div>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* Department Progress & Recent Leaves */}
      <section className="two-col-grid">
        {canViewDepartments && (
          <div className="card">
            <div className="card-header">
              <h2>Department Breakdown</h2>
              <span className="muted-text">{summary.totalDepartments} units</span>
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
                        <strong>{dept.employeeCount}</strong>{' '}
                        {dept.employeeCount === 1 ? 'person' : 'people'}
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
            <div>
              <h2>{canViewAllEmployees ? 'Recent Leave Requests' : 'My Recent Leave Requests'}</h2>
              <span className="muted-text">Latest submissions</span>
            </div>
            <Link
              to="/leaves"
              className="quick-link-chip"
              style={{ padding: '5px 10px', fontSize: 12 }}
            >
              <span>Manage</span>
              <ArrowRight size={13} aria-hidden="true" />
            </Link>
          </div>
          {summary.recentLeaveRequests.length === 0 ? (
            <p className="muted-text">No leave requests submitted yet.</p>
          ) : (
            <div className="compact-list">
              {summary.recentLeaveRequests.map((leave) => (
                <div key={leave.id} className="compact-row">
                  <div className="employee-cell">
                    <div className="avatar avatar--sm" aria-hidden="true">
                      {getInitials(leave.employeeName)}
                    </div>
                    <div style={{ minWidth: 0 }}>
                      <div className="row-title">{leave.employeeName}</div>
                      <div className="muted-text">
                        {leave.leaveType} · {leave.startDate} to {leave.endDate} ({leave.totalDays}d)
                      </div>
                    </div>
                  </div>
                  <StatusBadge status={leave.status} />
                </div>
              ))}
            </div>
          )}
        </div>
      </section>

      {/* Recent Hires Table */}
      {summary.recentHires.length > 0 && (
        <section className="card">
          <div className="card-header">
            <div>
              <h2>{canViewAllEmployees ? 'Recent Hires' : 'My Profile Summary'}</h2>
              <span className="muted-text">
                {canViewAllEmployees ? 'Newest team members' : 'Linked employee record'}
              </span>
            </div>
            <Link
              to="/employees"
              className="quick-link-chip"
              style={{ padding: '5px 10px', fontSize: 12 }}
            >
              <span>Directory</span>
              <ArrowRight size={13} aria-hidden="true" />
            </Link>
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
                    <td>
                      <code>{emp.employeeCode}</code>
                    </td>
                    <td>
                      <div className="employee-cell">
                        <div className="avatar avatar--sm" aria-hidden="true">
                          {getInitials(emp.fullName)}
                        </div>
                        <div style={{ minWidth: 0 }}>
                          <Link
                            to={`/employees/${emp.id}`}
                            className="row-title"
                            style={{ textDecoration: 'none' }}
                          >
                            {emp.fullName}
                          </Link>
                          <div className="muted-text">{emp.email}</div>
                        </div>
                      </div>
                    </td>
                    <td>{emp.jobTitle}</td>
                    <td>{emp.departmentName}</td>
                    <td>{emp.hireDate}</td>
                    <td>
                      <StatusBadge status={emp.status} />
                    </td>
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
