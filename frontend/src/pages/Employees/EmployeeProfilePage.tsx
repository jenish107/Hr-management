import { ArrowLeft, CalendarClock, FileText, Pencil, Shield } from 'lucide-react';
import { useCallback, useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { EmployeeModal } from '../../features/employees/components/EmployeeModal';
import { LifecycleModal } from '../../features/employees/components/LifecycleModal';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import { api } from '../../services/api';
import { employeeService } from '../../services/employeeService';
import type { AttendanceRecord } from '../../types/attendance.types';
import type {
  Designation,
  Employee,
  EmployeeHistoryEntry,
} from '../../types/employee.types';
import type { LeaveRequest } from '../../types/leave.types';
import { formatCurrency } from '../../utils/formatDate';

type ProfileTab =
  | 'personal'
  | 'employment'
  | 'attendance'
  | 'leave'
  | 'payroll'
  | 'performance'
  | 'documents'
  | 'assets'
  | 'history';

const TABS: { key: ProfileTab; label: string }[] = [
  { key: 'personal', label: 'Personal Information' },
  { key: 'employment', label: 'Employment' },
  { key: 'attendance', label: 'Attendance' },
  { key: 'leave', label: 'Leave' },
  { key: 'payroll', label: 'Payroll' },
  { key: 'performance', label: 'Performance' },
  { key: 'documents', label: 'Documents' },
  { key: 'assets', label: 'Assets' },
  { key: 'history', label: 'Activity History' },
];

export function EmployeeProfilePage() {
  const { id } = useParams<{ id: string }>();
  const empId = Number(id);
  const { user, hasPermission } = useAuth();
  const { departments, employees, dashboard } = useHrApp();

  const canEdit = hasPermission('employee.update');
  const canViewSalary = hasPermission('employee.salary.view');

  const [tab, setTab] = useState<ProfileTab>('personal');
  const [employee, setEmployee] = useState<Employee | null>(null);
  const [designations, setDesignations] = useState<Designation[]>([]);
  const [history, setHistory] = useState<EmployeeHistoryEntry[]>([]);
  const [attendanceRecords, setAttendanceRecords] = useState<AttendanceRecord[]>([]);
  const [leaveRecords, setLeaveRecords] = useState<LeaveRequest[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const editModal = useModal();
  const lifecycleModal = useModal();

  const reloadProfile = useCallback(async () => {
    if (!empId || Number.isNaN(empId)) return;
    const [empData, histData] = await Promise.all([
      employeeService.getById(empId),
      employeeService.getHistory(empId),
    ]);
    setEmployee(empData);
    setHistory(histData);
  }, [empId]);

  useEffect(() => {
    if (!empId || Number.isNaN(empId)) return;
    let active = true;
    Promise.all([
      employeeService.getById(empId),
      employeeService.getHistory(empId),
      employeeService.getDesignations().catch(() => []),
      api.get<AttendanceRecord[]>(`/api/attendance?employeeId=${empId}`).catch(() => []),
      api.get<LeaveRequest[]>(`/api/leaves?employeeId=${empId}`).catch(() => []),
    ])
      .then(([empData, histData, desigData, attData, lvData]) => {
        if (!active) return;
        setEmployee(empData);
        setHistory(histData);
        setDesignations(desigData);
        setAttendanceRecords(attData);
        setLeaveRecords(lvData);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Unable to load employee profile.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [empId]);

  if (loading) return <div className="state-box">Loading employee profile...</div>;
  if (error || !employee) {
    return (
      <div className="stack-md">
        <Link to="/employees" style={{ color: 'var(--primary)', textDecoration: 'none', fontSize: 13 }}>
          ← Back to Employees
        </Link>
        <div className="state-box state-box--error">{error ?? 'Employee not found.'}</div>
      </div>
    );
  }

  const initials = `${employee.firstName?.[0] ?? ''}${employee.lastName?.[0] ?? ''}`.toUpperCase() || 'E';
  const showSalary = canViewSalary || user?.employeeId === employee.id;

  return (
    <div className="stack-lg">
      <Breadcrumbs
        items={[
          { label: 'Dashboard', to: '/dashboard' },
          { label: 'Employees', to: '/employees' },
          { label: employee.fullName },
        ]}
      />

      <section
        className="card"
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          flexWrap: 'wrap',
          gap: 16,
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: 16 }}>
          <div
            style={{
              width: 56,
              height: 56,
              borderRadius: '50%',
              background: 'var(--primary-soft)',
              border: '1px solid var(--border)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              fontSize: 18,
              fontWeight: 700,
              color: 'var(--text)',
            }}
          >
            {initials}
          </div>
          <div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
              <h2 style={{ margin: 0 }}>{employee.fullName}</h2>
              <StatusBadge status={employee.status} />
            </div>
            <div className="muted-text" style={{ fontSize: 13, marginTop: 4 }}>
              <code>{employee.employeeCode}</code> · {employee.designationTitle ?? employee.jobTitle} ·{' '}
              {employee.departmentName} · {employee.branch ?? employee.location}
            </div>
          </div>
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <Link to="/employees">
            <Button variant="secondary" size="sm">
              <ArrowLeft size={14} />
              <span>Directory</span>
            </Button>
          </Link>
          {canEdit && (
            <>
              <Button variant="secondary" size="sm" onClick={lifecycleModal.open}>
                <Shield size={14} />
                <span>Lifecycle Action</span>
              </Button>
              <Button size="sm" onClick={editModal.open}>
                <Pencil size={14} />
                <span>Edit Profile</span>
              </Button>
            </>
          )}
        </div>
      </section>

      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
        {TABS.map((t) => (
          <Button
            key={t.key}
            size="sm"
            variant={tab === t.key ? 'primary' : 'secondary'}
            onClick={() => setTab(t.key)}
          >
            {t.label}
          </Button>
        ))}
      </div>

      <section className="card">
        {tab === 'personal' && (
          <div className="two-col-grid">
            <div className="stack-md">
              <h3>Contact Details</h3>
              <dl style={{ display: 'grid', gridTemplateColumns: '140px 1fr', rowGap: 10, fontSize: 13 }}>
                <dt className="muted-text">Work Email</dt>
                <dd>{employee.email}</dd>
                <dt className="muted-text">Personal Email</dt>
                <dd>{employee.personalEmail || '—'}</dd>
                <dt className="muted-text">Phone</dt>
                <dd>{employee.phone || '—'}</dd>
                <dt className="muted-text">Date of Birth</dt>
                <dd>{employee.dateOfBirth || '—'}</dd>
                <dt className="muted-text">Gender</dt>
                <dd>{employee.gender || '—'}</dd>
              </dl>
            </div>
            <div className="stack-md">
              <h3>Address & Emergency Contacts</h3>
              <div style={{ fontSize: 13 }}>
                {employee.address?.line1 ? (
                  <div>
                    {employee.address.line1}
                    {employee.address.line2 ? `, ${employee.address.line2}` : ''}
                    <br />
                    {[employee.address.city, employee.address.state, employee.address.postalCode]
                      .filter(Boolean)
                      .join(', ')}
                    {employee.address.country ? `, ${employee.address.country}` : ''}
                  </div>
                ) : (
                  <span className="muted-text">No address recorded yet.</span>
                )}
              </div>
              {(employee.emergencyContacts ?? []).length === 0 ? (
                <div className="muted-text" style={{ fontSize: 13 }}>No emergency contacts recorded.</div>
              ) : (
                employee.emergencyContacts?.map((c, idx) => (
                  <div
                    key={`${c.name}-${idx}`}
                    style={{
                      padding: 10,
                      borderRadius: 8,
                      border: '1px solid var(--border)',
                      fontSize: 13,
                    }}
                  >
                    <strong>{c.name}</strong> ({c.relationship}) · {c.phone}
                  </div>
                ))
              )}
            </div>
          </div>
        )}

        {tab === 'employment' && (
          <div className="two-col-grid">
            <div className="stack-md">
              <h3>Position & Organization</h3>
              <dl style={{ display: 'grid', gridTemplateColumns: '160px 1fr', rowGap: 10, fontSize: 13 }}>
                <dt className="muted-text">Employee Code</dt>
                <dd><code>{employee.employeeCode}</code></dd>
                <dt className="muted-text">Department</dt>
                <dd>{employee.departmentName}</dd>
                <dt className="muted-text">Designation</dt>
                <dd>{employee.designationTitle ?? employee.jobTitle}</dd>
                <dt className="muted-text">Team</dt>
                <dd>{employee.teamName || '—'}</dd>
                <dt className="muted-text">Branch</dt>
                <dd>{employee.branch ?? employee.location}</dd>
                <dt className="muted-text">Employment Type</dt>
                <dd>{employee.employmentType ?? 'FullTime'}</dd>
                <dt className="muted-text">Reporting Manager</dt>
                <dd>{employee.managerName ?? '—'}</dd>
                <dt className="muted-text">Team Leader</dt>
                <dd>{employee.teamLeaderName ?? '—'}</dd>
                <dt className="muted-text">Direct Reports</dt>
                <dd>{employee.directReportsCount ?? 0}</dd>
              </dl>
            </div>
            <div className="stack-md">
              <h3>Lifecycle Dates</h3>
              <dl style={{ display: 'grid', gridTemplateColumns: '160px 1fr', rowGap: 10, fontSize: 13 }}>
                <dt className="muted-text">Hire Date</dt>
                <dd>{employee.hireDate}</dd>
                <dt className="muted-text">Probation End</dt>
                <dd>{employee.probationEndDate ?? '—'}</dd>
                <dt className="muted-text">Confirmation Date</dt>
                <dd>{employee.confirmationDate ?? '—'}</dd>
                <dt className="muted-text">Resignation Date</dt>
                <dd>{employee.resignationDate ?? '—'}</dd>
                <dt className="muted-text">Termination Date</dt>
                <dd>{employee.terminationDate ?? '—'}</dd>
                <dt className="muted-text">Exit Reason</dt>
                <dd>{employee.exitReason ?? '—'}</dd>
                <dt className="muted-text">Country / Currency</dt>
                <dd>{employee.country ?? 'United States'} · {employee.payrollCurrency ?? 'USD'}</dd>
              </dl>
            </div>
          </div>
        )}

        {tab === 'attendance' && (
          attendanceRecords.length === 0 ? (
            <EmptyState
              icon={<CalendarClock size={26} />}
              title="No attendance records"
              description="Web and GPS attendance entries for this employee will appear here."
            />
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Date</th>
                    <th>Check-in</th>
                    <th>Check-out</th>
                    <th>Status</th>
                    <th>Notes</th>
                  </tr>
                </thead>
                <tbody>
                  {attendanceRecords.map((a) => (
                    <tr key={a.id}>
                      <td>{a.date}</td>
                      <td>{a.checkInTime ?? '—'}</td>
                      <td>{a.checkOutTime ?? '—'}</td>
                      <td><StatusBadge status={a.status} /></td>
                      <td className="muted-text">{a.notes || '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        )}

        {tab === 'leave' && (
          leaveRecords.length === 0 ? (
            <EmptyState
              icon={<CalendarClock size={26} />}
              title="No leave requests"
              description="Submitted leave requests and approvals for this employee will appear here."
            />
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Type</th>
                    <th>Dates</th>
                    <th>Days</th>
                    <th>Status</th>
                    <th>Reason</th>
                  </tr>
                </thead>
                <tbody>
                  {leaveRecords.map((l) => (
                    <tr key={l.id}>
                      <td>{l.leaveType}</td>
                      <td>{l.startDate} → {l.endDate}</td>
                      <td>{l.totalDays}d</td>
                      <td><StatusBadge status={l.status} /></td>
                      <td className="muted-text">{l.reason}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        )}

        {tab === 'payroll' && (
          showSalary ? (
            <div className="stack-md">
              <h3>Compensation Snapshot</h3>
              <div style={{ fontSize: 14 }}>
                Annual Base Salary:{' '}
                <strong>{formatCurrency(employee.salary)}</strong>{' '}
                <span className="muted-text">({employee.payrollCurrency ?? 'USD'})</span>
              </div>
              <p className="muted-text" style={{ fontSize: 13 }}>
                Full international payroll runs, tax breakdowns, and PDF payslips will be enabled in Phase 7.
              </p>
            </div>
          ) : (
            <EmptyState
              icon={<Shield size={26} />}
              title="Restricted Information"
              description="You do not have permission to view this employee's compensation details."
            />
          )
        )}

        {tab === 'performance' && (
          <EmptyState
            icon={<FileText size={26} />}
            title="Performance Reviews"
            description="Employee goals, KPIs, self-assessments, and quarterly/annual reviews will appear here in Phase 8."
          />
        )}

        {tab === 'documents' && (
          <EmptyState
            icon={<FileText size={26} />}
            title="Employee Documents"
            description="Contracts, IDs, offer letters, certificates, and expiry tracking will appear here in Phase 14."
          />
        )}

        {tab === 'assets' && (
          <EmptyState
            icon={<FileText size={26} />}
            title="Assigned Assets"
            description="Laptops, access badges, and company equipment assigned to this employee will appear here in Phase 11."
          />
        )}

        {tab === 'history' && (
          history.length === 0 ? (
            <EmptyState
              icon={<FileText size={26} />}
              title="No activity history yet"
              description="Profile updates, hierarchy changes, and lifecycle transitions will be recorded here."
            />
          ) : (
            <div className="compact-list">
              {history.map((h) => (
                <div key={h.id} className="compact-row">
                  <div>
                    <div className="row-title">{h.summary}</div>
                    <div className="muted-text" style={{ fontSize: 12 }}>
                      <code>{h.eventType}</code> · by {h.actorEmail} ·{' '}
                      {new Date(h.timestampUtc).toLocaleString()}
                    </div>
                  </div>
                </div>
              ))}
            </div>
          )
        )}
      </section>

      {canEdit && editModal.isOpen && (
        <EmployeeModal
          employee={employee}
          departments={departments.departments}
          designations={designations}
          managers={employees.employees}
          isClosing={editModal.isClosing}
          onClose={editModal.close}
          onSave={async (form) => {
            await employeeService.update(employee.id, form);
            await Promise.all([reloadProfile(), employees.loadEmployees(), dashboard.refresh()]);
          }}
        />
      )}

      {canEdit && lifecycleModal.isOpen && (
        <LifecycleModal
          employee={employee}
          isClosing={lifecycleModal.isClosing}
          onClose={lifecycleModal.close}
          onSubmit={async (payload) => {
            await employeeService.transitionLifecycle(employee.id, payload);
            await Promise.all([reloadProfile(), employees.loadEmployees(), dashboard.refresh()]);
          }}
        />
      )}
    </div>
  );
}
