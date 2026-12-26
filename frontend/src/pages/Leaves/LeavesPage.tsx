import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Calendar, CheckCircle2, GitBranch, Plus, XCircle } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { EmptyState } from '../../components/common/EmptyState';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { api } from '../../services/api';
import type { LeaveType } from '../../types/leave.types';
import { LEAVE_TYPE_OPTIONS } from '../../utils/constants';
import { getTodayIsoDate } from '../../utils/formatDate';

type LeaveTab = 'requests' | 'balances' | 'holidays' | 'types' | 'workflows';

interface LeaveTypeDef {
  id: number;
  name: string;
  code: string;
  annualQuotaDays: number;
  isPaid: boolean;
  allowHalfDay: boolean;
}

interface LeaveBalanceItem {
  id: number;
  leaveTypeCode: string;
  leaveTypeName: string;
  year: number;
  allocatedDays: number;
  usedDays: number;
  pendingDays: number;
  availableDays: number;
}

interface HolidayItem {
  id: number;
  name: string;
  date: string;
  country: string;
  isOptional: boolean;
}

interface WorkflowItem {
  id: number;
  name: string;
  module: string;
  description: string;
  isActive: boolean;
  steps: { id: number; stepOrder: number; name: string; approverType: string; approverRole?: string }[];
}

export function LeavesPage() {
  const { user, hasPermission } = useAuth();
  const canApprove = hasPermission('leave.approve');
  const canManageSettings = hasPermission('settings.manage');
  const canViewSettings = hasPermission('settings.view');

  const { leaves, employees } = useHrApp();
  const queryClient = useQueryClient();

  const [tab, setTab] = useState<LeaveTab>('requests');
  const [currentYear] = useState(() => new Date().getFullYear());
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [leaveType, setLeaveType] = useState<LeaveType>('Annual');
  const [startDate, setStartDate] = useState(getTodayIsoDate());
  const [endDate, setEndDate] = useState(getTodayIsoDate());
  const [isHalfDay, setIsHalfDay] = useState(false);
  const [reason, setReason] = useState('');

  const [newHoliday, setNewHoliday] = useState({ name: '', date: getTodayIsoDate(), country: 'United States' });

  const myEmpId =
    user?.employeeId ??
    employees.employees.find((e) => e.email.toLowerCase() === (user?.email.toLowerCase() ?? ''))?.id ??
    employees.employees[0]?.id;

  const typesQuery = useQuery({
    queryKey: queryKeys.leaves.types,
    queryFn: ({ signal }) => api.get<LeaveTypeDef[]>('/api/leaves/types', { signal }),
    enabled: tab === 'types',
    staleTime: STALE_TIMES.STATIC,
  });

  const holidaysQuery = useQuery({
    queryKey: queryKeys.leaves.holidays,
    queryFn: ({ signal }) => api.get<HolidayItem[]>('/api/leaves/holidays', { signal }),
    enabled: tab === 'holidays',
    staleTime: STALE_TIMES.STATIC,
  });

  const workflowsQuery = useQuery({
    queryKey: queryKeys.leaves.workflows('Leave'),
    queryFn: ({ signal }) => api.get<WorkflowItem[]>('/api/workflows?module=Leave', { signal }),
    enabled: canViewSettings && tab === 'workflows',
    staleTime: STALE_TIMES.STATIC,
  });

  const balancesQuery = useQuery({
    queryKey: queryKeys.leaves.balances(myEmpId),
    queryFn: ({ signal }) =>
      api.get<LeaveBalanceItem[]>(`/api/leaves/balances?employeeId=${myEmpId}`, { signal }),
    enabled: Boolean(myEmpId) && tab === 'balances',
    staleTime: STALE_TIMES.MEDIUM,
  });

  const types = typesQuery.data ?? [];
  const holidays = holidaysQuery.data ?? [];
  const workflows = workflowsQuery.data ?? [];
  const balances = balancesQuery.data ?? [];

  const handleApply = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!myEmpId) {
      setError('No linked employee record found.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post('/api/leaves/apply', {
        employeeId: myEmpId,
        leaveType,
        startDate,
        endDate: isHalfDay ? startDate : endDate,
        isHalfDay,
        halfDaySession: isHalfDay ? 'Morning' : null,
        reason: reason.trim(),
      });
      setReason('');
      setNotice('Leave request submitted and routed through approval workflow.');
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: queryKeys.leaves.all }),
        queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary }),
        queryClient.invalidateQueries({ queryKey: queryKeys.leaves.balances(myEmpId) }),
      ]);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to submit leave request.');
    }
  };

  const handleReview = async (id: number, status: 'Approved' | 'Rejected') => {
    setError(null);
    setNotice(null);
    try {
      await leaves.reviewLeaveRequest(id, status);
      setNotice(`Leave request #${id} ${status.toLowerCase()}.`);
      if (myEmpId) {
        void queryClient.invalidateQueries({ queryKey: queryKeys.leaves.balances(myEmpId) });
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to review leave request.');
    }
  };

  const handleAddHoliday = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await api.post<HolidayItem>('/api/leaves/holidays', {
        ...newHoliday,
        isOptional: false,
      });
      queryClient.setQueryData<HolidayItem[]>(queryKeys.leaves.holidays, (prev) =>
        [...(prev ?? []), created].sort((a, b) => a.date.localeCompare(b.date)),
      );
      setNewHoliday({ ...newHoliday, name: '' });
      setNotice(`Holiday "${created.name}" added.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to add holiday.');
    }
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Leave Management' }]} />

      <div className="tab-group" role="tablist" aria-label="Leave management sections">
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'requests'}
          className={`tab-btn ${tab === 'requests' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('requests')}
        >
          Requests ({leaves.leaves.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'balances'}
          className={`tab-btn ${tab === 'balances' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('balances')}
        >
          My Balances
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'holidays'}
          className={`tab-btn ${tab === 'holidays' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('holidays')}
        >
          <Calendar size={14} aria-hidden="true" />
          <span>Holidays ({holidays.length})</span>
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'types'}
          className={`tab-btn ${tab === 'types' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('types')}
        >
          Leave Types ({types.length})
        </button>
        {canViewSettings && (
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'workflows'}
            className={`tab-btn ${tab === 'workflows' ? 'tab-btn--active' : ''}`}
            onClick={() => setTab('workflows')}
          >
            <GitBranch size={14} aria-hidden="true" />
            <span>Workflows ({workflows.length})</span>
          </button>
        )}
      </div>

      {notice && <div className="notice-banner" role="status">{notice}</div>}
      {error && <div className="state-box state-box--error" role="alert">{error}</div>}

      {tab === 'requests' && (
        <div className="stack-lg">
          <section className="card stack-md">
            <h2>Apply for Leave</h2>
            <form className="form-grid" onSubmit={handleApply}>
              <label>
                <span>Leave Type</span>
                <Select
                  value={leaveType}
                  onChange={(v) => setLeaveType(v as LeaveType)}
                  ariaLabel="Leave type"
                  options={LEAVE_TYPE_OPTIONS.map((t) => ({ value: t, label: t }))}
                />
              </label>
              <label>
                <span>Start Date</span>
                <DatePicker value={startDate} onChange={setStartDate} ariaLabel="Start date" />
              </label>
              <label>
                <span>End Date</span>
                <DatePicker
                  value={isHalfDay ? startDate : endDate}
                  onChange={setEndDate}
                  disabled={isHalfDay}
                  ariaLabel="End date"
                />
              </label>
              <label
                style={{
                  display: 'flex',
                  flexDirection: 'row',
                  alignItems: 'center',
                  alignSelf: 'end',
                  gap: 8,
                  minHeight: 38,
                  cursor: 'pointer',
                }}
              >
                <input
                  type="checkbox"
                  checked={isHalfDay}
                  onChange={(e) => setIsHalfDay(e.target.checked)}
                />
                <span>Half-day leave (0.5d)</span>
              </label>
              <label className="form-full">
                <span>Reason *</span>
                <input
                  required
                  placeholder="Provide reason for leave request"
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                />
              </label>
              <div className="form-actions">
                <Button type="submit">
                  <Plus size={15} />
                  <span>Submit Leave Request</span>
                </Button>
              </div>
            </form>
          </section>

          <section className="card">
            <div className="card-header">
              <h2>Leave Requests</h2>
              <span className="muted-text">{leaves.leaves.length} requests</span>
            </div>
            {leaves.leaves.length === 0 ? (
              <EmptyState title="No leave requests" description="Submitted requests will appear here." />
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Type</th>
                      <th>Dates</th>
                      <th>Days</th>
                      <th>Reason</th>
                      <th>Status</th>
                      {canApprove && <th className="text-right">Review</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {leaves.leaves.map((l) => (
                      <tr key={l.id}>
                        <td>
                          <div className="row-title">{l.employeeName}</div>
                          <div className="muted-text">{l.departmentName}</div>
                        </td>
                        <td>{l.leaveType}</td>
                        <td>{l.startDate} → {l.endDate}</td>
                        <td>{l.totalDays}d</td>
                        <td className="muted-text">{l.reason}</td>
                        <td><StatusBadge status={l.status} /></td>
                        {canApprove && (
                          <td className="text-right">
                            {l.status === 'Pending' ? (
                              <div style={{ display: 'inline-flex', gap: 6 }}>
                                <Button size="sm" onClick={() => void handleReview(l.id, 'Approved')}>
                                  <CheckCircle2 size={14} />
                                  <span>Approve</span>
                                </Button>
                                <Button size="sm" variant="secondary" onClick={() => void handleReview(l.id, 'Rejected')}>
                                  <XCircle size={14} />
                                  <span>Reject</span>
                                </Button>
                              </div>
                            ) : (
                              <span className="muted-text">{l.reviewedBy ?? 'Reviewed'}</span>
                            )}
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </div>
      )}

      {tab === 'balances' && (
        <section className="card">
          <div className="card-header">
            <h2>Leave Balances ({currentYear})</h2>
          </div>
          {balances.length === 0 ? (
            <EmptyState title="No balances initialized" description="Link an employee record to view leave balances." />
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Leave Type</th>
                    <th>Allocated</th>
                    <th>Used</th>
                    <th>Pending</th>
                    <th>Available</th>
                  </tr>
                </thead>
                <tbody>
                  {balances.map((b) => (
                    <tr key={b.id}>
                      <td>
                        <div className="row-title">{b.leaveTypeName}</div>
                        <code>{b.leaveTypeCode}</code>
                      </td>
                      <td>{b.allocatedDays}</td>
                      <td>{b.usedDays}</td>
                      <td>{b.pendingDays}</td>
                      <td><strong>{b.availableDays}</strong></td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {tab === 'holidays' && (
        <div className="stack-lg">
          {canManageSettings && (
            <section className="card stack-md">
              <h2>Add Holiday</h2>
              <form className="form-grid" onSubmit={handleAddHoliday}>
                <label>
                  <span>Name *</span>
                  <input required value={newHoliday.name} onChange={(e) => setNewHoliday({ ...newHoliday, name: e.target.value })} />
                </label>
                <label>
                  <span>Date</span>
                  <DatePicker value={newHoliday.date} onChange={(d) => setNewHoliday({ ...newHoliday, date: d })} ariaLabel="Holiday date" />
                </label>
                <label>
                  <span>Country</span>
                  <input value={newHoliday.country} onChange={(e) => setNewHoliday({ ...newHoliday, country: e.target.value })} />
                </label>
                <div className="form-actions">
                  <Button type="submit">Add Holiday</Button>
                </div>
              </form>
            </section>
          )}
          <section className="card">
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Date</th>
                    <th>Holiday</th>
                    <th>Country</th>
                    <th>Type</th>
                  </tr>
                </thead>
                <tbody>
                  {holidays.map((h) => (
                    <tr key={h.id}>
                      <td>{h.date}</td>
                      <td className="row-title">{h.name}</td>
                      <td>{h.country}</td>
                      <td>{h.isOptional ? 'Optional' : 'Company Holiday'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {tab === 'types' && (
        <section className="card">
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Code</th>
                  <th>Name</th>
                  <th>Annual Quota</th>
                  <th>Paid</th>
                  <th>Half-Day</th>
                </tr>
              </thead>
              <tbody>
                {types.map((t) => (
                  <tr key={t.id}>
                    <td><code>{t.code}</code></td>
                    <td className="row-title">{t.name}</td>
                    <td>{t.annualQuotaDays} days</td>
                    <td>{t.isPaid ? 'Yes' : 'Unpaid'}</td>
                    <td>{t.allowHalfDay ? 'Allowed' : 'No'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {tab === 'workflows' && (
        <section className="card stack-md">
          <div className="card-header">
            <h2>Configured Approval Workflows</h2>
            <span className="muted-text">Snapshot-based sequential &amp; parallel chains</span>
          </div>
          {workflows.length === 0 ? (
            <EmptyState title="No workflows configured" description="Workflows will appear here." />
          ) : (
            workflows.map((w) => (
              <div
                key={w.id}
                style={{
                  padding: 14,
                  borderRadius: 10,
                  border: '1px solid var(--border)',
                  background: 'var(--surface-muted)',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <strong>{w.name}</strong>
                  <StatusBadge status={w.isActive ? 'Active' : 'Inactive'} />
                </div>
                <div className="muted-text" style={{ fontSize: 12, marginTop: 4 }}>{w.description}</div>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginTop: 10, fontSize: 12 }}>
                  {w.steps.map((s) => (
                    <span
                      key={s.id}
                      style={{
                        padding: '4px 10px',
                        borderRadius: 6,
                        border: '1px solid var(--border)',
                        background: 'var(--surface)',
                      }}
                    >
                      {s.stepOrder}. {s.name} ({s.approverRole ?? s.approverType})
                    </span>
                  ))}
                </div>
              </div>
            ))
          )}
        </section>
      )}
    </div>
  );
}
