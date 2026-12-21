import {
  Building2,
  CalendarClock,
  DollarSign,
  UserCheck,
  Users,
} from 'lucide-react';
import { StatCard } from '../../../components/common/StatCard';
import { StatusBadge } from '../../../components/common/StatusBadge';
import { useAuth } from '../../../hooks/useAuth';
import type { DashboardSummary } from '../../../types/dashboard.types';
import { formatCurrency } from '../../../utils/formatDate';

interface DashboardOverviewProps {
  summary: DashboardSummary;
}

export function DashboardOverview({ summary }: DashboardOverviewProps) {
  const { user } = useAuth();
  const isHr = user?.role === 'HR';

  const maxHeadcount = Math.max(
    1,
    ...summary.departmentBreakdown.map((dept) => dept.employeeCount),
  );

  return (
    <div className="stack-lg">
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
        {isHr && (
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
        <StatCard
          title="Annual Payroll"
          value={formatCurrency(summary.totalAnnualPayroll)}
          subtitle="Active & probation staff"
          icon={<DollarSign size={20} />}
          accent="rose"
        />
      </section>

      <section className="two-col-grid">
        {isHr && (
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
            <h2>Recent Leave Requests</h2>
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

      <section className="card">
        <div className="card-header">
          <h2>Recent Hires</h2>
          <span className="muted-text">Newest team members</span>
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
    </div>
  );
}

