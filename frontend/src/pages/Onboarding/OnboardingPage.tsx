import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  ArrowRight,
  CalendarClock,
  CheckCircle2,
  ClipboardList,
  Plus,
  Search,
  UserPlus,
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
import { onboardingService } from '../../features/onboarding/services/onboardingService';
import type { CreateOnboardingPayload } from '../../features/onboarding/types';
import { useAuth } from '../../hooks/useAuth';
import { useDebounce } from '../../hooks/useDebounce';
import { useModal } from '../../hooks/useModal';
import { departmentService } from '../../services/departmentService';
import { employeeService } from '../../services/employeeService';

function formatDisplayDate(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? value : d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
}

const STATUS_OPTIONS = [
  { value: 'All', label: 'All Statuses' },
  { value: 'Draft', label: 'Draft' },
  { value: 'PendingApproval', label: 'Pending Approval' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Approved', label: 'Approved' },
  { value: 'Rejected', label: 'Rejected' },
  { value: 'Completed', label: 'Completed' },
];

const EMPLOYMENT_OPTIONS = [
  { value: 'FullTime', label: 'Full Time' },
  { value: 'PartTime', label: 'Part Time' },
  { value: 'Contract', label: 'Contract' },
  { value: 'Intern', label: 'Intern' },
];

const CURRENCY_OPTIONS = [
  { value: 'USD', label: 'USD' },
  { value: 'INR', label: 'INR' },
  { value: 'GBP', label: 'GBP' },
  { value: 'EUR', label: 'EUR' },
];

function getDefaultJoiningDate(): string {
  const date = new Date();
  date.setDate(date.getDate() + 7);
  return date.toISOString().slice(0, 10);
}

function mapStatusBadge(status: string): string {
  switch (status) {
    case 'Completed':
    case 'Approved':
      return 'Active';
    case 'Rejected':
    case 'Cancelled':
      return 'Rejected';
    case 'PendingApproval':
    case 'InProgress':
    case 'Draft':
      return 'Pending';
    default:
      return status;
  }
}

export function OnboardingPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('onboarding.manage');
  const createModal = useModal();

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const debouncedSearch = useDebounce(search, 250);

  // Create form state
  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [jobTitle, setJobTitle] = useState('');
  const [departmentId, setDepartmentId] = useState('');
  const [managerId, setManagerId] = useState('');
  const [employmentType, setEmploymentType] = useState<
    'FullTime' | 'PartTime' | 'Contract' | 'Intern'
  >('FullTime');
  const [location, setLocation] = useState('Headquarters');
  const [country, setCountry] = useState('United States');
  const [currency, setCurrency] = useState('USD');
  const [joiningDate, setJoiningDate] = useState(getDefaultJoiningDate);
  const [offeredSalary, setOfferedSalary] = useState('0');
  const [notes, setNotes] = useState('');

  const summaryQuery = useQuery({
    queryKey: queryKeys.onboarding.summary,
    queryFn: ({ signal }) => onboardingService.getSummary(signal),
    staleTime: STALE_TIMES.MEDIUM,
  });

  const listQuery = useQuery({
    queryKey: queryKeys.onboarding.list({ status: statusFilter, search: debouncedSearch }),
    queryFn: ({ signal }) =>
      onboardingService.getAll({ status: statusFilter, search: debouncedSearch }, signal),
    staleTime: STALE_TIMES.MEDIUM,
  });

  const departmentsQuery = useQuery({
    queryKey: queryKeys.departments.all,
    queryFn: ({ signal }) => departmentService.getAll(signal),
    enabled: canManage && createModal.isOpen,
    staleTime: STALE_TIMES.STATIC,
  });

  const managersQuery = useQuery({
    queryKey: queryKeys.employees.list({ page: 1, pageSize: 200 }),
    queryFn: ({ signal }) => employeeService.getAll({ page: 1, pageSize: 200 }, signal),
    enabled: canManage && createModal.isOpen,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const departmentOptions = useMemo(
    () =>
      (departmentsQuery.data ?? []).map((d) => ({
        value: String(d.id),
        label: d.name,
        hint: d.code,
      })),
    [departmentsQuery.data],
  );

  const managerOptions = useMemo(
    () => [
      { value: '', label: 'Unassigned' },
      ...(managersQuery.data?.items ?? []).map((emp) => ({
        value: String(emp.id),
        label: emp.fullName,
        hint: emp.jobTitle,
      })),
    ],
    [managersQuery.data],
  );

  const createMutation = useMutation({
    mutationFn: (payload: CreateOnboardingPayload) => onboardingService.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.onboarding.all });
      setSuccess(`Created onboarding record for ${created.firstName} ${created.lastName}.`);
      setFirstName('');
      setLastName('');
      setEmail('');
      setPhone('');
      setJobTitle('');
      setDepartmentId('');
      setManagerId('');
      setOfferedSalary('0');
      setNotes('');
      setJoiningDate(getDefaultJoiningDate());
      createModal.close();
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to create onboarding record.');
    },
  });

  const handleCreate = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    const deptNum = Number(departmentId);
    if (!Number.isFinite(deptNum) || deptNum <= 0) {
      setError('Please select a department.');
      return;
    }

    createMutation.mutate({
      firstName: firstName.trim(),
      lastName: lastName.trim(),
      email: email.trim(),
      phone: phone.trim(),
      jobTitle: jobTitle.trim(),
      departmentId: deptNum,
      managerId: managerId ? Number(managerId) : null,
      employmentType,
      location: location.trim() || 'Headquarters',
      country: country.trim() || 'United States',
      payrollCurrency: currency,
      joiningDate,
      offeredSalary: Math.max(0, Number(offeredSalary) || 0),
      notes: notes.trim(),
      seedDefaultChecklist: true,
    });
  };

  const summary = summaryQuery.data;
  const records = listQuery.data ?? [];

  return (
    <div className="stack-lg">
      <div className="page-header-row">
        <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Onboarding' }]} />
        {canManage && (
          <Button onClick={() => { setError(null); setSuccess(null); createModal.open(); }}>
            <Plus size={16} aria-hidden="true" />
            <span>New Onboarding</span>
          </Button>
        )}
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
      <section className="stats-grid" aria-label="Onboarding Metrics">
        <StatCard
          title="Total Onboardings"
          value={String(summary?.totalRecords ?? 0)}
          subtitle={`${summary?.averageCompletionPercent ?? 0}% avg completion`}
          icon={<Users size={20} />}
          accent="indigo"
        />
        <StatCard
          title="Pending Approval"
          value={String(summary?.pendingApprovalCount ?? 0)}
          subtitle={`${summary?.draftCount ?? 0} in draft`}
          icon={<ClipboardList size={20} />}
          accent="amber"
        />
        <StatCard
          title="In Progress"
          value={String(summary?.inProgressCount ?? 0)}
          subtitle={`${summary?.upcomingJoinersNext30Days ?? 0} joining in 30 days`}
          icon={<CalendarClock size={20} />}
          accent="sky"
        />
        <StatCard
          title="Completed"
          value={String(summary?.completedCount ?? 0)}
          subtitle="Converted to employees"
          icon={<CheckCircle2 size={20} />}
          accent="emerald"
        />
      </section>

      {/* Onboarding List */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Onboarding Pipeline ({records.length})</h2>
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
                placeholder="Search name, email, role..."
                aria-label="Search onboarding records"
                style={{ paddingLeft: '2rem', minWidth: '220px' }}
              />
            </div>
            <div style={{ minWidth: '170px' }}>
              <Select
                value={statusFilter}
                options={STATUS_OPTIONS}
                onChange={setStatusFilter}
                ariaLabel="Filter onboarding by status"
              />
            </div>
          </div>
        </div>

        {listQuery.isLoading ? (
          <div className="state-box">Loading onboarding records...</div>
        ) : listQuery.isError ? (
          <div className="state-box state-box--error stack-md">
            <p>
              {listQuery.error instanceof Error
                ? listQuery.error.message
                : 'Failed to load onboarding records.'}
            </p>
            <Button variant="secondary" onClick={() => void listQuery.refetch()}>
              Retry
            </Button>
          </div>
        ) : records.length === 0 ? (
          <EmptyState
            icon={<UserPlus size={26} />}
            title="No onboarding records found"
            description={
              canManage
                ? 'Start a new employee onboarding workflow with default checklists, documents, and HR approvals.'
                : 'No onboarding records are currently assigned to you.'
            }
          />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>New Hire</th>
                  <th>Role &amp; Department</th>
                  <th>Joining Date</th>
                  <th>Progress</th>
                  <th>Status</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {records.map((rec) => (
                  <tr key={rec.id}>
                    <td>
                      <div className="row-title">{rec.fullName}</div>
                      <div className="muted-text" style={{ fontSize: '0.8rem' }}>
                        {rec.email}
                      </div>
                    </td>
                    <td>
                      <div>{rec.jobTitle}</div>
                      <div className="muted-text" style={{ fontSize: '0.8rem' }}>
                        {rec.departmentName}
                      </div>
                    </td>
                    <td>{formatDisplayDate(rec.joiningDate)}</td>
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
                              width: `${rec.completionPercent}%`,
                              height: '100%',
                              background:
                                rec.completionPercent === 100
                                  ? 'var(--success, #10b981)'
                                  : 'var(--accent-primary, #6366f1)',
                              transition: 'width 0.25s ease',
                            }}
                          />
                        </div>
                        <span style={{ fontSize: '0.8rem', minWidth: '34px' }}>
                          {rec.completionPercent}%
                        </span>
                      </div>
                      <div className="muted-text" style={{ fontSize: '0.75rem' }}>
                        {rec.completedTasks}/{rec.totalTasks} tasks
                      </div>
                    </td>
                    <td>
                      <StatusBadge status={mapStatusBadge(rec.status)} />
                    </td>
                    <td>
                      <Link
                        to={`/onboarding/${rec.id}`}
                        className="quick-link-chip"
                        aria-label={`View onboarding for ${rec.fullName}`}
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
          title="Start Employee Onboarding"
          isClosing={createModal.isClosing}
          onClose={createModal.close}
        >
          <form className="stack-md" onSubmit={handleCreate}>
            <div className="form-grid">
              <label>
                <span>First Name *</span>
                <input
                  required
                  value={firstName}
                  onChange={(e) => setFirstName(e.target.value)}
                  placeholder="Aarav"
                />
              </label>
              <label>
                <span>Last Name *</span>
                <input
                  required
                  value={lastName}
                  onChange={(e) => setLastName(e.target.value)}
                  placeholder="Patel"
                />
              </label>
              <label>
                <span>Work Email *</span>
                <input
                  required
                  type="email"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  placeholder="aarav.patel@company.com"
                />
              </label>
              <label>
                <span>Phone</span>
                <input
                  value={phone}
                  onChange={(e) => setPhone(e.target.value)}
                  placeholder="+1 555 0100"
                />
              </label>
              <label>
                <span>Job Title *</span>
                <input
                  required
                  value={jobTitle}
                  onChange={(e) => setJobTitle(e.target.value)}
                  placeholder="Software Engineer"
                />
              </label>
              <label>
                <span>Department *</span>
                <Select
                  value={departmentId}
                  options={departmentOptions}
                  onChange={setDepartmentId}
                  placeholder={departmentsQuery.isLoading ? 'Loading...' : 'Select department'}
                  ariaLabel="Onboarding department"
                  disabled={departmentsQuery.isLoading}
                />
              </label>
              <label>
                <span>Reporting Manager</span>
                <Select
                  value={managerId}
                  options={managerOptions}
                  onChange={setManagerId}
                  placeholder={managersQuery.isLoading ? 'Loading...' : 'Select manager'}
                  ariaLabel="Onboarding manager"
                  disabled={managersQuery.isLoading}
                />
              </label>
              <label>
                <span>Employment Type</span>
                <Select
                  value={employmentType}
                  options={EMPLOYMENT_OPTIONS}
                  onChange={(val) =>
                    setEmploymentType(val as 'FullTime' | 'PartTime' | 'Contract' | 'Intern')
                  }
                  ariaLabel="Employment type"
                />
              </label>
              <label>
                <span>Joining Date *</span>
                <DatePicker
                  mode="single"
                  value={joiningDate}
                  onChange={setJoiningDate}
                  ariaLabel="Joining date"
                />
              </label>
              <label>
                <span>Offered Salary</span>
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  value={offeredSalary}
                  onChange={(e) => setOfferedSalary(e.target.value)}
                />
              </label>
              <label>
                <span>Currency</span>
                <Select
                  value={currency}
                  options={CURRENCY_OPTIONS}
                  onChange={setCurrency}
                  ariaLabel="Currency"
                />
              </label>
              <label>
                <span>Location</span>
                <input
                  value={location}
                  onChange={(e) => setLocation(e.target.value)}
                  placeholder="Headquarters"
                />
              </label>
              <label>
                <span>Country</span>
                <input
                  value={country}
                  onChange={(e) => setCountry(e.target.value)}
                  placeholder="United States"
                />
              </label>
            </div>
            <label>
              <span>Notes</span>
              <input
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Optional joining instructions or equipment requirements"
              />
            </label>
            <div className="form-actions">
              <Button variant="secondary" type="button" onClick={createModal.close}>
                Cancel
              </Button>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'Creating...' : 'Create Onboarding'}
              </Button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
