import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowRight,
  CalendarClock,
  CheckCircle2,
  ClipboardCheck,
  LogOut,
  Plus,
  Search,
  Users,
} from 'lucide-react';
import { useMemo, useState, type SubmitEvent } from 'react';
import { Link } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { EmptyState } from '../../components/common/EmptyState';
import { Modal } from '../../components/common/Modal';
import { Select } from '../../components/common/Select';
import { StatCard } from '../../components/common/StatCard';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { offboardingService } from '../../features/offboarding/services/offboardingService';
import type {
  CreateOffboardingPayload,
  OffboardingType,
} from '../../features/offboarding/types';
import { useAuth } from '../../hooks/useAuth';
import { useDebounce } from '../../hooks/useDebounce';
import { useModal } from '../../hooks/useModal';
import { employeeService } from '../../services/employeeService';
import { getTodayIsoDate } from '../../utils/formatDate';

const STATUS_OPTIONS = [
  { value: 'All', label: 'All Statuses' },
  { value: 'Draft', label: 'Draft' },
  { value: 'PendingApproval', label: 'Pending Approval' },
  { value: 'ClearancePending', label: 'Clearance Pending' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Rejected', label: 'Rejected' },
  { value: 'Completed', label: 'Completed' },
];

const EXIT_TYPE_OPTIONS = [
  { value: 'Resignation', label: 'Resignation' },
  { value: 'Termination', label: 'Termination' },
  { value: 'Retirement', label: 'Retirement' },
  { value: 'ContractEnd', label: 'Contract End' },
];

function getDefaultLwd(): string {
  const d = new Date();
  d.setDate(d.getDate() + 30);
  return d.toISOString().slice(0, 10);
}

function formatDisplayDate(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? value
    : d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
}

function mapStatusBadge(status: string): string {
  switch (status) {
    case 'Completed':
      return 'Active';
    case 'Rejected':
    case 'Cancelled':
      return 'Rejected';
    default:
      return 'Pending';
  }
}

export function OffboardingPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('offboarding.manage');
  const createModal = useModal();

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const debouncedSearch = useDebounce(search, 250);

  // Create form state
  const [employeeId, setEmployeeId] = useState('');
  const [type, setType] = useState<OffboardingType>('Resignation');
  const [resignationDate, setResignationDate] = useState(getTodayIsoDate);
  const [lastWorkingDay, setLastWorkingDay] = useState(getDefaultLwd);
  const [noticePeriodDays, setNoticePeriodDays] = useState('30');
  const [reason, setReason] = useState('');
  const [notes, setNotes] = useState('');

  const summaryQuery = useQuery({
    queryKey: queryKeys.offboarding.summary,
    queryFn: ({ signal }) => offboardingService.getSummary(signal),
    staleTime: STALE_TIMES.MEDIUM,
  });

  const listQuery = useQuery({
    queryKey: queryKeys.offboarding.list({ status: statusFilter, search: debouncedSearch }),
    queryFn: ({ signal }) =>
      offboardingService.getAll({ status: statusFilter, search: debouncedSearch }, signal),
    staleTime: STALE_TIMES.MEDIUM,
  });

  const employeesQuery = useQuery({
    queryKey: queryKeys.employees.list({ page: 1, pageSize: 200 }),
    queryFn: ({ signal }) => employeeService.getAll({ page: 1, pageSize: 200 }, signal),
    enabled: canManage && createModal.isOpen,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const employeeOptions = useMemo(
    () =>
      (employeesQuery.data?.items ?? []).map((emp) => ({
        value: String(emp.id),
        label: emp.fullName,
        hint: emp.departmentName,
      })),
    [employeesQuery.data],
  );

  const createMutation = useMutation({
    mutationFn: (payload: CreateOffboardingPayload) => offboardingService.create(payload),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.offboarding.all });
      setSuccess(
        canManage
          ? 'Offboarding record created with default clearance checklist.'
          : 'Your resignation request draft has been created.',
      );
      setEmployeeId('');
      setType('Resignation');
      setResignationDate(getTodayIsoDate());
      setLastWorkingDay(getDefaultLwd());
      setNoticePeriodDays('30');
      setReason('');
      setNotes('');
      createModal.close();
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to create offboarding record.');
    },
  });

  const handleCreate = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);

    if (canManage && !employeeId) {
      setError('Please select an employee.');
      return;
    }

    createMutation.mutate({
      employeeId: canManage ? Number(employeeId) : undefined,
      type: canManage ? type : 'Resignation',
      resignationDate,
      lastWorkingDay,
      noticePeriodDays: Math.max(0, Number(noticePeriodDays) || 0),
      reason: reason.trim(),
      notes: notes.trim(),
      seedDefaultClearance: true,
    });
  };

  const summary = summaryQuery.data;
  const records = listQuery.data ?? [];

  return (
    <div className="stack-lg">
      <div className="page-header-row">
        <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Offboarding' }]} />
        <Button
          onClick={() => {
            setError(null);
            setSuccess(null);
            createModal.open();
          }}
        >
          <Plus size={16} aria-hidden="true" />
          <span>{canManage ? 'New Offboarding' : 'Submit Resignation'}</span>
        </Button>
      </div>

      {error && (
        <div className="state-box state-box--error" role="alert">
          {error}
        </div>
      )}
      {success && (
        <div className="state-box" role="status">
          {success}
        </div>
      )}

      {/* KPI Strip */}
      <section className="stats-grid" aria-label="Offboarding Metrics">
        <StatCard
          title="Total Exits"
          value={String(summary?.totalRecords ?? 0)}
          subtitle={`${summary?.averageClearancePercent ?? 0}% avg clearance`}
          icon={<Users size={20} />}
          accent="indigo"
        />
        <StatCard
          title="Pending Approval"
          value={String(summary?.pendingApprovalCount ?? 0)}
          subtitle={`${summary?.draftCount ?? 0} in draft`}
          icon={<CalendarClock size={20} />}
          accent="amber"
        />
        <StatCard
          title="Clearance Pending"
          value={String(summary?.clearancePendingCount ?? 0)}
          subtitle={`${summary?.exitsNext30Days ?? 0} leaving in 30 days`}
          icon={<ClipboardCheck size={20} />}
          accent="sky"
        />
        <StatCard
          title="Completed"
          value={String(summary?.completedCount ?? 0)}
          subtitle="Clearance finalized"
          icon={<CheckCircle2 size={20} />}
          accent="emerald"
        />
      </section>

      {/* Exit Pipeline */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Offboarding Pipeline ({records.length})</h2>
          <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ position: 'relative', display: 'flex', alignItems: 'center' }}>
              <Search
                size={15}
                aria-hidden="true"
                style={{ position: 'absolute', left: '0.65rem', opacity: 0.6 }}
              />
              <input
                type="search"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Search employee, code, dept..."
                aria-label="Search offboarding records"
                style={{ paddingLeft: '2rem', minWidth: '220px' }}
              />
            </div>
            <div style={{ minWidth: '170px' }}>
              <Select
                value={statusFilter}
                options={STATUS_OPTIONS}
                onChange={setStatusFilter}
                ariaLabel="Filter offboarding by status"
              />
            </div>
          </div>
        </div>

        {listQuery.isLoading ? (
          <div className="state-box">Loading offboarding records...</div>
        ) : listQuery.isError ? (
          <div className="state-box state-box--error stack-md">
            <p>
              {listQuery.error instanceof Error
                ? listQuery.error.message
                : 'Failed to load offboarding records.'}
            </p>
            <Button variant="secondary" onClick={() => void listQuery.refetch()}>
              Retry
            </Button>
          </div>
        ) : records.length === 0 ? (
          <EmptyState
            icon={<LogOut size={26} />}
            title="No offboarding records"
            description={
              canManage
                ? 'Initiate employee exit workflows with approvals, IT/Finance clearances, exit interviews, and controlled deactivation.'
                : 'You have no active or past resignation records.'
            }
          />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Last Working Day</th>
                  <th>Clearance</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {records.map((rec) => (
                  <tr key={rec.id}>
                    <td>
                      <div className="row-title">{rec.employeeName}</div>
                      <div className="muted-text" style={{ fontSize: '0.8rem' }}>
                        {rec.employeeCode} · {rec.departmentName}
                      </div>
                    </td>
                    <td>{rec.type}</td>
                    <td>{formatDisplayDate(rec.lastWorkingDay)}</td>
                    <td style={{ minWidth: '150px' }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem' }}>
                        <div
                          style={{
                            flex: 1,
                            height: '8px',
                            borderRadius: '999px',
                            background: 'var(--border-subtle, rgba(148,163,184,0.2))',
                            overflow: 'hidden',
                          }}
                        >
                          <div
                            style={{
                              width: `${rec.clearancePercent}%`,
                              height: '100%',
                              background:
                                rec.clearancePercent === 100
                                  ? 'var(--success, #10b981)'
                                  : 'var(--accent-primary, #6366f1)',
                              transition: 'width 0.25s ease',
                            }}
                          />
                        </div>
                        <span style={{ fontSize: '0.8rem', minWidth: '34px' }}>
                          {rec.clearancePercent}%
                        </span>
                      </div>
                      <div className="muted-text" style={{ fontSize: '0.75rem' }}>
                        {rec.completedTasks}/{rec.totalTasks} tasks · {rec.status}
                      </div>
                    </td>
                    <td>
                      <StatusBadge status={mapStatusBadge(rec.status)} />
                    </td>
                    <td>
                      <Link
                        to={`/offboarding/${rec.id}`}
                        className="quick-link-chip"
                        aria-label={`View offboarding for ${rec.employeeName}`}
                      >
                        <span>Open</span>
                        <ArrowRight size={14} aria-hidden="true" />
                      </Link>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {createModal.isOpen && (
        <Modal
          title={canManage ? 'Initiate Employee Offboarding' : 'Submit Resignation Request'}
          isClosing={createModal.isClosing}
          onClose={createModal.close}
        >
          <form className="stack-md" onSubmit={handleCreate}>
            <div className="form-grid">
              {canManage && (
                <>
                  <label>
                    <span>Employee *</span>
                    <Select
                      value={employeeId}
                      options={employeeOptions}
                      onChange={setEmployeeId}
                      placeholder={employeesQuery.isLoading ? 'Loading...' : 'Select employee'}
                      ariaLabel="Employee to offboard"
                      disabled={employeesQuery.isLoading}
                    />
                  </label>
                  <label>
                    <span>Exit Type</span>
                    <Select
                      value={type}
                      options={EXIT_TYPE_OPTIONS}
                      onChange={(val) => setType(val as OffboardingType)}
                      ariaLabel="Exit type"
                    />
                  </label>
                </>
              )}
              <label>
                <span>Resignation / Notice Date *</span>
                <DatePicker
                  mode="single"
                  value={resignationDate}
                  onChange={setResignationDate}
                  ariaLabel="Resignation date"
                />
              </label>
              <label>
                <span>Last Working Day *</span>
                <DatePicker
                  mode="single"
                  value={lastWorkingDay}
                  onChange={setLastWorkingDay}
                  ariaLabel="Last working day"
                />
              </label>
              <label>
                <span>Notice Period (days)</span>
                <input
                  type="number"
                  min="0"
                  max="365"
                  value={noticePeriodDays}
                  onChange={(e) => setNoticePeriodDays(e.target.value)}
                />
              </label>
            </div>
            <label>
              <span>Reason *</span>
              <input
                required
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="Reason for exit or resignation"
              />
            </label>
            <label>
              <span>Notes</span>
              <input
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Optional handover or settlement notes"
              />
            </label>
            <div className="form-actions">
              <Button variant="secondary" type="button" onClick={createModal.close}>
                Cancel
              </Button>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'Saving...' : 'Create Offboarding'}
              </Button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}

