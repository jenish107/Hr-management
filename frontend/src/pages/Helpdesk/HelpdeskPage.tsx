import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowRight,
  CheckCircle2,
  Clock,
  LifeBuoy,
  MessageSquare,
  Plus,
  Search,
} from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Link } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { Modal } from '../../components/common/Modal';
import { Select } from '../../components/common/Select';
import { StatCard } from '../../components/common/StatCard';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { helpdeskService } from '../../features/helpdesk/services/helpdeskService';
import type {
  CreateHelpdeskTicketPayload,
  HelpdeskCategory,
  HelpdeskPriority,
} from '../../features/helpdesk/types';
import { useAuth } from '../../hooks/useAuth';
import { useDebounce } from '../../hooks/useDebounce';
import { useModal } from '../../hooks/useModal';

const STATUS_FILTER_OPTIONS = [
  { value: 'All', label: 'All Statuses' },
  { value: 'Open', label: 'Open' },
  { value: 'Assigned', label: 'Assigned' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'WaitingForEmployee', label: 'Waiting For Employee' },
  { value: 'Resolved', label: 'Resolved' },
  { value: 'Closed', label: 'Closed' },
  { value: 'Reopened', label: 'Reopened' },
];

const CATEGORY_OPTIONS = [
  { value: 'Payroll', label: 'Payroll' },
  { value: 'Attendance', label: 'Attendance' },
  { value: 'Leave', label: 'Leave' },
  { value: 'Documents', label: 'Documents' },
  { value: 'Benefits', label: 'Benefits' },
  { value: 'ITSupport', label: 'IT Support' },
  { value: 'GeneralHR', label: 'General HR' },
];

const CATEGORY_FILTER_OPTIONS = [{ value: 'All', label: 'All Categories' }, ...CATEGORY_OPTIONS];

const PRIORITY_OPTIONS = [
  { value: 'Low', label: 'Low' },
  { value: 'Medium', label: 'Medium' },
  { value: 'High', label: 'High' },
  { value: 'Urgent', label: 'Urgent' },
];

const PRIORITY_FILTER_OPTIONS = [{ value: 'All', label: 'All Priorities' }, ...PRIORITY_OPTIONS];

function formatDisplayDate(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? value
    : d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
}

function mapStatusBadge(status: string): string {
  if (status === 'Resolved' || status === 'Closed') return 'Active';
  return 'Pending';
}

export function HelpdeskPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canCreate = hasPermission('helpdesk.create');
  const canManage = hasPermission('helpdesk.manage') || hasPermission('helpdesk.assign');
  const createModal = useModal();

  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const [categoryFilter, setCategoryFilter] = useState('All');
  const [priorityFilter, setPriorityFilter] = useState('All');
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const debouncedSearch = useDebounce(search, 250);

  // Create form
  const [subject, setSubject] = useState('');
  const [description, setDescription] = useState('');
  const [category, setCategory] = useState<HelpdeskCategory>('GeneralHR');
  const [priority, setPriority] = useState<HelpdeskPriority>('Medium');

  const summaryQuery = useQuery({
    queryKey: queryKeys.helpdesk.summary,
    queryFn: ({ signal }) => helpdeskService.getSummary(signal),
    staleTime: STALE_TIMES.SHORT,
  });

  const listQuery = useQuery({
    queryKey: queryKeys.helpdesk.list({
      status: statusFilter,
      category: categoryFilter,
      priority: priorityFilter,
      search: debouncedSearch,
    }),
    queryFn: ({ signal }) =>
      helpdeskService.getAll(
        {
          status: statusFilter,
          category: categoryFilter,
          priority: priorityFilter,
          search: debouncedSearch,
        },
        signal,
      ),
    staleTime: STALE_TIMES.SHORT,
  });

  const createMutation = useMutation({
    mutationFn: (payload: CreateHelpdeskTicketPayload) => helpdeskService.create(payload),
    onSuccess: (created) => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.helpdesk.all });
      setSuccess(`Created ticket ${created.ticketNumber}: "${created.subject}".`);
      setSubject('');
      setDescription('');
      setCategory('GeneralHR');
      setPriority('Medium');
      createModal.close();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to create ticket.'),
  });

  const handleCreate = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    createMutation.mutate({
      subject: subject.trim(),
      description: description.trim(),
      category,
      priority,
    });
  };

  const summary = summaryQuery.data;
  const tickets = listQuery.data ?? [];

  return (
    <div className="stack-lg">
      <div className="page-header-row">
        <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'HR Helpdesk' }]} />
        {canCreate && (
          <Button
            onClick={() => {
              setError(null);
              setSuccess(null);
              createModal.open();
            }}
          >
            <Plus size={16} aria-hidden="true" />
            <span>Raise Ticket</span>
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
      <section className="stats-grid" aria-label="Helpdesk Metrics">
        <StatCard
          title="Open / Reopened"
          value={String(summary?.openCount ?? 0)}
          subtitle={`${summary?.totalTickets ?? 0} total tickets`}
          icon={<LifeBuoy size={20} />}
          accent="indigo"
        />
        <StatCard
          title="In Progress"
          value={String(summary?.inProgressCount ?? 0)}
          subtitle={`${summary?.waitingForEmployeeCount ?? 0} awaiting reply`}
          icon={<Clock size={20} />}
          accent="sky"
        />
        <StatCard
          title="High / Urgent"
          value={String(summary?.urgentOrHighCount ?? 0)}
          subtitle="Active priority tickets"
          icon={<AlertTriangle size={20} />}
          accent="rose"
        />
        <StatCard
          title="Resolved / Closed"
          value={String(summary?.resolvedOrClosedCount ?? 0)}
          subtitle="Completed requests"
          icon={<CheckCircle2 size={20} />}
          accent="emerald"
        />
      </section>

      {/* Tickets Table */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>{canManage ? 'Support Tickets' : 'My Support Tickets'} ({tickets.length})</h2>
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
                placeholder="Search ticket #, subject..."
                aria-label="Search helpdesk tickets"
                style={{ paddingLeft: '2rem', minWidth: '210px' }}
              />
            </div>
            <div style={{ minWidth: '155px' }}>
              <Select
                value={statusFilter}
                options={STATUS_FILTER_OPTIONS}
                onChange={setStatusFilter}
                ariaLabel="Filter by status"
              />
            </div>
            <div style={{ minWidth: '150px' }}>
              <Select
                value={categoryFilter}
                options={CATEGORY_FILTER_OPTIONS}
                onChange={setCategoryFilter}
                ariaLabel="Filter by category"
              />
            </div>
            <div style={{ minWidth: '140px' }}>
              <Select
                value={priorityFilter}
                options={PRIORITY_FILTER_OPTIONS}
                onChange={setPriorityFilter}
                ariaLabel="Filter by priority"
              />
            </div>
          </div>
        </div>

        {listQuery.isLoading ? (
          <div className="state-box">Loading tickets...</div>
        ) : listQuery.isError ? (
          <div className="state-box state-box--error stack-md">
            <p>
              {listQuery.error instanceof Error
                ? listQuery.error.message
                : 'Failed to load tickets.'}
            </p>
            <Button variant="secondary" onClick={() => void listQuery.refetch()}>
              Retry
            </Button>
          </div>
        ) : tickets.length === 0 ? (
          <EmptyState
            icon={<LifeBuoy size={26} />}
            title="No support tickets found"
            description={
              canCreate
                ? 'Raise a confidential HR ticket for payroll, attendance, leave, documents, or benefits.'
                : 'No tickets match your current filters.'
            }
          />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Ticket</th>
                  <th>Category</th>
                  <th>Priority</th>
                  <th>Assigned To</th>
                  <th>Status</th>
                  <th>Updated</th>
                  <th>Action</th>
                </tr>
              </thead>
              <tbody>
                {tickets.map((t) => (
                  <tr key={t.id}>
                    <td>
                      <div className="row-title">
                        <code>{t.ticketNumber}</code> {t.subject}
                      </div>
                      <div className="muted-text" style={{ fontSize: '0.8rem' }}>
                        {t.employeeName} ·{' '}
                        <MessageSquare size={12} style={{ verticalAlign: 'middle' }} />{' '}
                        {t.messageCount}
                      </div>
                    </td>
                    <td>{t.category}</td>
                    <td>
                      <span
                        className={
                          t.priority === 'Urgent' || t.priority === 'High'
                            ? 'row-title'
                            : 'muted-text'
                        }
                      >
                        {t.priority}
                      </span>
                    </td>
                    <td>{t.assignedToName ?? 'Unassigned'}</td>
                    <td>
                      <div>
                        <StatusBadge status={mapStatusBadge(t.status)} />
                      </div>
                      <div className="muted-text" style={{ fontSize: '0.75rem' }}>
                        {t.status}
                      </div>
                    </td>
                    <td>{formatDisplayDate(t.updatedAtUtc)}</td>
                    <td>
                      <Link
                        to={`/helpdesk/${t.id}`}
                        className="quick-link-chip"
                        aria-label={`Open ticket ${t.ticketNumber}`}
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
          title="Raise HR Support Ticket"
          isClosing={createModal.isClosing}
          onClose={createModal.close}
        >
          <form className="stack-md" onSubmit={handleCreate}>
            <label>
              <span>Subject *</span>
              <input
                required
                value={subject}
                onChange={(e) => setSubject(e.target.value)}
                placeholder="Brief summary of your request"
              />
            </label>
            <div className="form-grid">
              <label>
                <span>Category</span>
                <Select
                  value={category}
                  options={CATEGORY_OPTIONS}
                  onChange={(val) => setCategory(val as HelpdeskCategory)}
                  ariaLabel="Ticket category"
                />
              </label>
              <label>
                <span>Priority</span>
                <Select
                  value={priority}
                  options={PRIORITY_OPTIONS}
                  onChange={(val) => setPriority(val as HelpdeskPriority)}
                  ariaLabel="Ticket priority"
                />
              </label>
            </div>
            <label>
              <span>Description *</span>
              <textarea
                required
                rows={4}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
                placeholder="Provide details so HR can help quickly..."
                style={{ width: '100%', padding: '0.65rem', borderRadius: '8px' }}
              />
            </label>
            <div className="form-actions">
              <Button variant="secondary" type="button" onClick={createModal.close}>
                Cancel
              </Button>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'Submitting...' : 'Submit Ticket'}
              </Button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}

