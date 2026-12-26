import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  Plus,
  Send,
  ShieldAlert,
  UserX,
  XCircle,
} from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { offboardingService } from '../../features/offboarding/services/offboardingService';
import type {
  OffboardingClearanceCategory,
  OffboardingTaskStatus,
  SettlementStatus,
} from '../../features/offboarding/types';
import { useAuth } from '../../hooks/useAuth';

const CATEGORY_OPTIONS = [
  { value: 'IT', label: 'IT' },
  { value: 'Finance', label: 'Finance' },
  { value: 'HR', label: 'HR' },
  { value: 'Documents', label: 'Documents' },
  { value: 'Manager', label: 'Manager' },
];

const TASK_STATUS_OPTIONS = [
  { value: 'Pending', label: 'Pending' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Completed', label: 'Completed' },
];

const SETTLEMENT_OPTIONS = [
  { value: 'Pending', label: 'Pending' },
  { value: 'Calculated', label: 'Calculated' },
  { value: 'Approved', label: 'Approved' },
  { value: 'Paid', label: 'Paid' },
];

function formatDisplayDate(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? value
    : d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
}

export function OffboardingDetailPage() {
  const { id } = useParams<{ id: string }>();
  const offboardingId = Number(id);
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canManage = hasPermission('offboarding.manage');
  const canApprove = hasPermission('offboarding.approve');
  const canClearance = hasPermission('offboarding.clearance');

  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [reviewComment, setReviewComment] = useState('');

  // New clearance task
  const [taskTitle, setTaskTitle] = useState('');
  const [taskCategory, setTaskCategory] = useState<OffboardingClearanceCategory>('IT');
  const [taskDueDate, setTaskDueDate] = useState('');
  const [taskRequired, setTaskRequired] = useState(true);

  // Exit interview state
  const [rating, setRating] = useState('4');
  const [leavingReason, setLeavingReason] = useState('');
  const [likes, setLikes] = useState('');
  const [improvements, setImprovements] = useState('');
  const [wouldRecommend, setWouldRecommend] = useState(true);
  const [eligibleRehire, setEligibleRehire] = useState(true);

  // Completion controls
  const [deactivateAccount, setDeactivateAccount] = useState(true);
  const [settlementStatus, setSettlementStatus] = useState<SettlementStatus>('Approved');
  const [settlementAmount, setSettlementAmount] = useState('0');

  const detailQuery = useQuery({
    queryKey: queryKeys.offboarding.detail(offboardingId),
    queryFn: ({ signal }) => offboardingService.getById(offboardingId, signal),
    enabled: Number.isFinite(offboardingId) && offboardingId > 0,
    staleTime: STALE_TIMES.SHORT,
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.offboarding.detail(offboardingId) });
    void queryClient.invalidateQueries({ queryKey: queryKeys.offboarding.all });
  };

  const submitMutation = useMutation({
    mutationFn: () => offboardingService.submitForApproval(offboardingId),
    onSuccess: () => {
      setSuccess('Offboarding submitted for approval.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to submit.'),
  });

  const reviewMutation = useMutation({
    mutationFn: (action: 'Approved' | 'Rejected') =>
      offboardingService.review(offboardingId, action, reviewComment.trim() || undefined),
    onSuccess: (_, action) => {
      setSuccess(`Offboarding ${action.toLowerCase()}. Account deactivation remains a separate final action.`);
      setReviewComment('');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to review.'),
  });

  const addTaskMutation = useMutation({
    mutationFn: () =>
      offboardingService.addTask(offboardingId, {
        title: taskTitle.trim(),
        category: taskCategory,
        dueDate: taskDueDate || null,
        isRequired: taskRequired,
      }),
    onSuccess: () => {
      setTaskTitle('');
      setTaskDueDate('');
      setSuccess('Clearance task added.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to add task.'),
  });

  const updateTaskMutation = useMutation({
    mutationFn: ({ taskId, status }: { taskId: number; status: OffboardingTaskStatus }) =>
      offboardingService.updateTaskStatus(offboardingId, taskId, status),
    onSuccess: () => invalidate(),
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to update task.'),
  });

  const exitInterviewMutation = useMutation({
    mutationFn: () =>
      offboardingService.saveExitInterview(offboardingId, {
        overallExperienceRating: Math.min(5, Math.max(1, Number(rating) || 3)),
        reasonForLeaving: leavingReason.trim(),
        likesAboutCompany: likes.trim(),
        areasForImprovement: improvements.trim(),
        wouldRecommendCompany: wouldRecommend,
        eligibleForRehire: eligibleRehire,
      }),
    onSuccess: () => {
      setSuccess('Exit interview feedback saved.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to save exit interview.'),
  });

  const completeMutation = useMutation({
    mutationFn: () =>
      offboardingService.complete(offboardingId, {
        deactivateAccount,
        finalSettlementStatus: settlementStatus,
        finalSettlementAmount: Math.max(0, Number(settlementAmount) || 0),
      }),
    onSuccess: (res) => {
      setSuccess(
        res.accountDeactivatedNow
          ? 'Offboarding completed and user account deactivated (all sessions revoked).'
          : 'Offboarding completed. Historical employee and payroll records preserved.',
      );
      invalidate();
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to complete offboarding.'),
  });

  const handleAddTask = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!taskTitle.trim()) return;
    setError(null);
    setSuccess(null);
    addTaskMutation.mutate();
  };

  const handleSaveInterview = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    exitInterviewMutation.mutate();
  };

  if (detailQuery.isLoading) {
    return <div className="state-box">Loading offboarding details...</div>;
  }

  if (detailQuery.isError || !detailQuery.data) {
    return (
      <div className="stack-md">
        <Breadcrumbs
          items={[
            { label: 'Dashboard', to: '/dashboard' },
            { label: 'Offboarding', to: '/offboarding' },
            { label: 'Detail' },
          ]}
        />
        <div className="state-box state-box--error stack-md">
          <p>
            {detailQuery.error instanceof Error
              ? detailQuery.error.message
              : 'Offboarding record not found or access denied.'}
          </p>
          <Link to="/offboarding" className="quick-link-chip">
            Back to Offboarding
          </Link>
        </div>
      </div>
    );
  }

  const { record, tasks, approvalInstance, approvalActions } = detailQuery.data;
  const isLocked = record.status === 'Completed' || record.status === 'Cancelled';
  const isSelf = user?.employeeId === record.employeeId || user?.email?.toLowerCase() === record.employeeEmail.toLowerCase();
  const requiredIncomplete = tasks.filter((t) => t.isRequired && t.status !== 'Completed').length;

  return (
    <div className="stack-lg">
      <Breadcrumbs
        items={[
          { label: 'Dashboard', to: '/dashboard' },
          { label: 'Offboarding', to: '/offboarding' },
          { label: record.employeeName },
        ]}
      />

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

      {/* Header Profile */}
      <section className="card stack-md">
        <div className="card-header">
          <div>
            <h2 style={{ marginBottom: '0.25rem' }}>{record.employeeName}</h2>
            <p className="muted-text">
              {record.employeeCode} · {record.jobTitle} · {record.departmentName} · {record.type}
            </p>
          </div>
          <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', flexWrap: 'wrap' }}>
            <StatusBadge
              status={
                record.status === 'Completed'
                  ? 'Active'
                  : record.status === 'Rejected'
                    ? 'Rejected'
                    : 'Pending'
              }
            />
            {record.accountDeactivated && (
              <span className="quick-link-chip">
                <UserX size={14} aria-hidden="true" />
                <span>Account Deactivated</span>
              </span>
            )}
          </div>
        </div>

        <div className="form-grid">
          <div>
            <span className="muted-text">Status</span>
            <div><strong>{record.status}</strong></div>
          </div>
          <div>
            <span className="muted-text">Resignation Date</span>
            <div>{formatDisplayDate(record.resignationDate)}</div>
          </div>
          <div>
            <span className="muted-text">Last Working Day</span>
            <div>{formatDisplayDate(record.lastWorkingDay)}</div>
          </div>
          <div>
            <span className="muted-text">Notice Period</span>
            <div>{record.noticePeriodDays} days</div>
          </div>
          <div>
            <span className="muted-text">Settlement</span>
            <div>{record.settlementStatus}</div>
          </div>
          <div>
            <span className="muted-text">Clearance Progress</span>
            <div>
              <strong>{record.clearancePercent}%</strong> ({record.completedTasks}/{record.totalTasks})
            </div>
          </div>
        </div>

        <div>
          <span className="muted-text">Reason</span>
          <div>{record.reason}</div>
        </div>

        <div
          style={{
            height: '10px',
            borderRadius: '999px',
            background: 'var(--border-subtle, rgba(148,163,184,0.2))',
            overflow: 'hidden',
          }}
        >
          <div
            style={{
              width: `${record.clearancePercent}%`,
              height: '100%',
              background:
                record.clearancePercent === 100
                  ? 'var(--success, #10b981)'
                  : 'var(--accent-primary, #6366f1)',
              transition: 'width 0.3s ease',
            }}
          />
        </div>

        {record.rejectionReason && (
          <div className="state-box state-box--error">
            <strong>Rejection reason:</strong> {record.rejectionReason}
          </div>
        )}

        {/* Approval & Submit Actions */}
        {!isLocked && (
          <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap', alignItems: 'center' }}>
            {(record.status === 'Draft' || record.status === 'Rejected') && (canManage || isSelf) && (
              <Button
                disabled={submitMutation.isPending}
                onClick={() => {
                  setError(null);
                  setSuccess(null);
                  submitMutation.mutate();
                }}
              >
                <Send size={15} aria-hidden="true" />
                <span>{submitMutation.isPending ? 'Submitting...' : 'Submit for Approval'}</span>
              </Button>
            )}

            {record.status === 'PendingApproval' && canApprove && !isSelf && (
              <>
                <input
                  value={reviewComment}
                  onChange={(e) => setReviewComment(e.target.value)}
                  placeholder="Optional approval/rejection comment"
                  style={{ minWidth: '240px' }}
                />
                <Button
                  disabled={reviewMutation.isPending}
                  onClick={() => {
                    setError(null);
                    setSuccess(null);
                    reviewMutation.mutate('Approved');
                  }}
                >
                  <CheckCircle2 size={15} aria-hidden="true" />
                  <span>Approve</span>
                </Button>
                <Button
                  variant="secondary"
                  disabled={reviewMutation.isPending}
                  onClick={() => {
                    setError(null);
                    setSuccess(null);
                    reviewMutation.mutate('Rejected');
                  }}
                >
                  <XCircle size={15} aria-hidden="true" />
                  <span>Reject</span>
                </Button>
              </>
            )}
          </div>
        )}
      </section>

      {/* Clearance Checklist */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Clearance Checklist ({tasks.length})</h2>
        </div>

        {canManage && !isLocked && (
          <form className="form-grid" onSubmit={handleAddTask}>
            <label>
              <span>Task Title *</span>
              <input
                required
                value={taskTitle}
                onChange={(e) => setTaskTitle(e.target.value)}
                placeholder="Collect corporate credit card"
              />
            </label>
            <label>
              <span>Category</span>
              <Select
                value={taskCategory}
                options={CATEGORY_OPTIONS}
                onChange={(val) => setTaskCategory(val as OffboardingClearanceCategory)}
                ariaLabel="Clearance category"
              />
            </label>
            <label>
              <span>Due Date</span>
              <DatePicker
                mode="single"
                value={taskDueDate}
                onChange={setTaskDueDate}
                clearable
                ariaLabel="Clearance due date"
              />
            </label>
            <label
              style={{
                display: 'flex',
                flexDirection: 'row',
                alignItems: 'center',
                alignSelf: 'end',
                gap: '0.5rem',
                minHeight: 38,
                cursor: 'pointer',
              }}
            >
              <input
                type="checkbox"
                checked={taskRequired}
                onChange={(e) => setTaskRequired(e.target.checked)}
                style={{ width: 'auto' }}
              />
              <span>Required</span>
            </label>
            <div className="form-actions">
              <Button type="submit" disabled={addTaskMutation.isPending}>
                <Plus size={14} aria-hidden="true" />
                <span>Add Task</span>
              </Button>
            </div>
          </form>
        )}

        <div className="table-wrap">
          <table className="data-table">
            <thead>
              <tr>
                <th>Clearance Item</th>
                <th>Category</th>
                <th>Due Date</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {tasks.map((task) => (
                <tr key={task.id}>
                  <td>
                    <div className="row-title">
                      {task.title}{' '}
                      {task.isRequired && (
                        <span className="muted-text" style={{ fontSize: '0.75rem' }}>
                          (Required)
                        </span>
                      )}
                    </div>
                    {task.description && (
                      <div className="muted-text" style={{ fontSize: '0.8rem' }}>
                        {task.description}
                      </div>
                    )}
                    {task.assignedToName && (
                      <div className="muted-text" style={{ fontSize: '0.75rem' }}>
                        Assigned to: {task.assignedToName}
                      </div>
                    )}
                  </td>
                  <td>{task.category}</td>
                  <td>{task.dueDate ? formatDisplayDate(task.dueDate) : '—'}</td>
                  <td style={{ minWidth: '150px' }}>
                    {isLocked || (!canManage && !canClearance) ? (
                      <StatusBadge status={task.status === 'Completed' ? 'Active' : 'Pending'} />
                    ) : (
                      <Select
                        value={task.status}
                        options={TASK_STATUS_OPTIONS}
                        onChange={(val) =>
                          updateTaskMutation.mutate({
                            taskId: task.id,
                            status: val as OffboardingTaskStatus,
                          })
                        }
                        ariaLabel={`Update clearance for ${task.title}`}
                        disabled={updateTaskMutation.isPending}
                      />
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {/* Controlled Final Completion & Deactivation */}
      {canManage && (record.status === 'ClearancePending' || record.status === 'InProgress') && (
        <section className="card stack-md">
          <div className="card-header">
            <h2>
              <ShieldAlert size={18} style={{ marginRight: '0.4rem', verticalAlign: 'middle' }} />
              Finalize Offboarding &amp; Controlled Deactivation
            </h2>
          </div>
          <p className="muted-text">
            Completing offboarding marks the employee as Resigned/Terminated while preserving all
            historical employee and payroll records. Deactivating the login account also immediately
            revokes all refresh tokens.
          </p>
          <div className="form-grid">
            <label>
              <span>Final Settlement Status</span>
              <Select
                value={settlementStatus}
                options={SETTLEMENT_OPTIONS}
                onChange={(val) => setSettlementStatus(val as SettlementStatus)}
                ariaLabel="Final settlement status"
              />
            </label>
            <label>
              <span>Final Settlement Amount</span>
              <input
                type="number"
                min="0"
                step="0.01"
                value={settlementAmount}
                onChange={(e) => setSettlementAmount(e.target.value)}
              />
            </label>
            <label
              style={{
                display: 'flex',
                flexDirection: 'row',
                alignItems: 'center',
                alignSelf: 'end',
                gap: '0.5rem',
                minHeight: 38,
                cursor: 'pointer',
              }}
            >
              <input
                type="checkbox"
                checked={deactivateAccount}
                onChange={(e) => setDeactivateAccount(e.target.checked)}
                style={{ width: 'auto' }}
              />
              <span>Deactivate user login account &amp; revoke sessions</span>
            </label>
          </div>
          <div className="form-actions">
            <Button
              disabled={completeMutation.isPending || requiredIncomplete > 0}
              onClick={() => {
                setError(null);
                setSuccess(null);
                completeMutation.mutate();
              }}
            >
              <UserX size={15} aria-hidden="true" />
              <span>
                {completeMutation.isPending
                  ? 'Completing...'
                  : requiredIncomplete > 0
                    ? `Complete (${requiredIncomplete} required clearance task(s) left)`
                    : 'Complete Offboarding'}
              </span>
            </Button>
          </div>
        </section>
      )}

      {/* Exit Interview */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Exit Interview</h2>
          {record.exitInterview && (
            <span className="muted-text">
              Saved {formatDisplayDate(record.exitInterview.recordedAtUtc)} · Rating:{' '}
              {record.exitInterview.overallExperienceRating}/5
            </span>
          )}
        </div>
        {(canManage || isSelf) ? (
          <form className="stack-md" onSubmit={handleSaveInterview}>
            <div className="form-grid">
              <label>
                <span>Overall Experience (1-5)</span>
                <input
                  type="number"
                  min="1"
                  max="5"
                  value={rating}
                  onChange={(e) => setRating(e.target.value)}
                />
              </label>
              <label
              style={{
                display: 'flex',
                flexDirection: 'row',
                alignItems: 'center',
                alignSelf: 'end',
                gap: '0.5rem',
                minHeight: 38,
                cursor: 'pointer',
              }}
            >
                <input
                  type="checkbox"
                  checked={wouldRecommend}
                  onChange={(e) => setWouldRecommend(e.target.checked)}
                  style={{ width: 'auto' }}
                />
                <span>Would recommend company</span>
              </label>
              {canManage && (
                <label
              style={{
                display: 'flex',
                flexDirection: 'row',
                alignItems: 'center',
                alignSelf: 'end',
                gap: '0.5rem',
                minHeight: 38,
                cursor: 'pointer',
              }}
            >
                  <input
                    type="checkbox"
                    checked={eligibleRehire}
                    onChange={(e) => setEligibleRehire(e.target.checked)}
                    style={{ width: 'auto' }}
                  />
                  <span>Eligible for rehire</span>
                </label>
              )}
            </div>
            <label>
              <span>Reason for Leaving</span>
              <input
                value={leavingReason}
                onChange={(e) => setLeavingReason(e.target.value)}
                placeholder={record.exitInterview?.reasonForLeaving || 'Career growth, relocation, etc.'}
              />
            </label>
            <label>
              <span>What went well</span>
              <input
                value={likes}
                onChange={(e) => setLikes(e.target.value)}
                placeholder={record.exitInterview?.likesAboutCompany || 'Team culture, mentorship, etc.'}
              />
            </label>
            <label>
              <span>Areas for improvement</span>
              <input
                value={improvements}
                onChange={(e) => setImprovements(e.target.value)}
                placeholder={record.exitInterview?.areasForImprovement || 'Constructive feedback'}
              />
            </label>
            <div className="form-actions">
              <Button type="submit" disabled={exitInterviewMutation.isPending}>
                {exitInterviewMutation.isPending ? 'Saving...' : 'Save Exit Interview'}
              </Button>
            </div>
          </form>
        ) : (
          <p className="muted-text">Exit interview details are restricted to HR and the employee.</p>
        )}
      </section>

      {/* Approval History */}
      {approvalInstance && (
        <section className="card stack-md">
          <div className="card-header">
            <h2>Approval Workflow: {approvalInstance.workflowNameSnapshot}</h2>
            <StatusBadge
              status={
                approvalInstance.status === 'Approved'
                  ? 'Active'
                  : approvalInstance.status === 'Rejected'
                    ? 'Rejected'
                    : 'Pending'
              }
            />
          </div>
          {approvalActions.length === 0 ? (
            <p className="muted-text">Awaiting approval decision.</p>
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Step</th>
                    <th>Action</th>
                    <th>Actor</th>
                    <th>Comment</th>
                    <th>Time</th>
                  </tr>
                </thead>
                <tbody>
                  {approvalActions.map((act) => (
                    <tr key={act.id}>
                      <td>Step {act.stepOrder}</td>
                      <td>
                        <StatusBadge
                          status={act.action === 'Approved' ? 'Active' : 'Rejected'}
                        />
                      </td>
                      <td>
                        {act.actorEmail} ({act.actorRole})
                      </td>
                      <td>{act.comment || '—'}</td>
                      <td>{formatDisplayDate(act.timestampUtc)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}
    </div>
  );
}

