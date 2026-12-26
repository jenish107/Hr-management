import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  FileText,
  Plus,
  Send,
  Trash2,
  Upload,
  UserCheck,
  XCircle,
} from 'lucide-react';
import { useState, type ChangeEvent, type SubmitEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { onboardingService } from '../../features/onboarding/services/onboardingService';
import type {
  OnboardingTaskCategory,
  OnboardingTaskStatus,
} from '../../features/onboarding/types';
import { useAuth } from '../../hooks/useAuth';
import { enterpriseService } from '../../services/enterpriseService';

function formatDisplayDate(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime()) ? value : d.toLocaleDateString('en-US', { month: 'short', day: 'numeric', year: 'numeric' });
}

const TASK_CATEGORY_OPTIONS = [
  { value: 'HR', label: 'HR' },
  { value: 'IT', label: 'IT' },
  { value: 'Documents', label: 'Documents' },
  { value: 'Manager', label: 'Manager' },
  { value: 'Orientation', label: 'Orientation' },
];

const TASK_STATUS_OPTIONS = [
  { value: 'Pending', label: 'Pending' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'Completed', label: 'Completed' },
];

export function OnboardingDetailPage() {
  const { id } = useParams<{ id: string }>();
  const onboardingId = Number(id);
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('onboarding.manage');

  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [reviewComment, setReviewComment] = useState('');

  // New task form
  const [taskTitle, setTaskTitle] = useState('');
  const [taskCategory, setTaskCategory] = useState<OnboardingTaskCategory>('HR');
  const [taskDueDate, setTaskDueDate] = useState('');
  const [taskRequired, setTaskRequired] = useState(true);

  // Document upload
  const [docTitle, setDocTitle] = useState('');
  const [uploading, setUploading] = useState(false);

  const detailQuery = useQuery({
    queryKey: queryKeys.onboarding.detail(onboardingId),
    queryFn: ({ signal }) => onboardingService.getById(onboardingId, signal),
    enabled: Number.isFinite(onboardingId) && onboardingId > 0,
    staleTime: STALE_TIMES.SHORT,
  });

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.onboarding.detail(onboardingId) });
    void queryClient.invalidateQueries({ queryKey: queryKeys.onboarding.all });
  };

  const submitApprovalMutation = useMutation({
    mutationFn: () => onboardingService.submitForApproval(onboardingId),
    onSuccess: () => {
      setSuccess('Onboarding submitted for HR approval.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to submit for approval.'),
  });

  const reviewMutation = useMutation({
    mutationFn: (action: 'Approved' | 'Rejected') =>
      onboardingService.review(onboardingId, action, reviewComment.trim() || undefined),
    onSuccess: (_, action) => {
      setSuccess(`Onboarding ${action.toLowerCase()}.`);
      setReviewComment('');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to review onboarding.'),
  });

  const addTaskMutation = useMutation({
    mutationFn: () =>
      onboardingService.addTask(onboardingId, {
        title: taskTitle.trim(),
        category: taskCategory,
        dueDate: taskDueDate || null,
        isRequired: taskRequired,
      }),
    onSuccess: () => {
      setTaskTitle('');
      setTaskDueDate('');
      setSuccess('Checklist task added.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to add task.'),
  });

  const updateTaskMutation = useMutation({
    mutationFn: ({ taskId, status }: { taskId: number; status: OnboardingTaskStatus }) =>
      onboardingService.updateTaskStatus(onboardingId, taskId, status),
    onSuccess: () => {
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to update task status.'),
  });

  const deleteTaskMutation = useMutation({
    mutationFn: (taskId: number) => onboardingService.deleteTask(onboardingId, taskId),
    onSuccess: () => {
      setSuccess('Task removed.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to remove task.'),
  });

  const completeMutation = useMutation({
    mutationFn: () => onboardingService.completeAndCreateEmployee(onboardingId),
    onSuccess: (res) => {
      setSuccess(
        `Onboarding completed! Created employee record (${res.employee.employeeCode}).`,
      );
      invalidate();
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
    },
    onError: (err) =>
      setError(err instanceof Error ? err.message : 'Unable to complete onboarding.'),
  });

  const handleAddTask = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!taskTitle.trim()) return;
    setError(null);
    setSuccess(null);
    addTaskMutation.mutate();
  };

  const handleDocumentUpload = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setError(null);
    setSuccess(null);
    setUploading(true);
    try {
      const formData = new FormData();
      formData.append('file', file);
      formData.append('title', docTitle.trim() || file.name);
      formData.append('category', 'Onboarding');
      const uploaded = await enterpriseService.uploadDocument(formData);
      await onboardingService.linkDocument(onboardingId, uploaded.id);
      setDocTitle('');
      setSuccess(`Uploaded and linked "${uploaded.originalFileName}".`);
      invalidate();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to upload document.');
    } finally {
      setUploading(false);
      e.target.value = '';
    }
  };

  if (detailQuery.isLoading) {
    return <div className="state-box">Loading onboarding details...</div>;
  }

  if (detailQuery.isError || !detailQuery.data) {
    return (
      <div className="stack-md">
        <Breadcrumbs
          items={[
            { label: 'Dashboard', to: '/dashboard' },
            { label: 'Onboarding', to: '/onboarding' },
            { label: 'Detail' },
          ]}
        />
        <div className="state-box state-box--error stack-md">
          <p>
            {detailQuery.error instanceof Error
              ? detailQuery.error.message
              : 'Onboarding record not found or access denied.'}
          </p>
          <Link to="/onboarding" className="quick-link-chip">
            Back to Onboarding
          </Link>
        </div>
      </div>
    );
  }

  const { record, tasks, documents, approvalInstance, approvalActions } = detailQuery.data;
  const isLocked = record.status === 'Completed' || record.status === 'Cancelled';
  const requiredIncomplete = tasks.filter((t) => t.isRequired && t.status !== 'Completed').length;

  return (
    <div className="stack-lg">
      <Breadcrumbs
        items={[
          { label: 'Dashboard', to: '/dashboard' },
          { label: 'Onboarding', to: '/onboarding' },
          { label: record.fullName },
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

      {/* Header Profile Card */}
      <section className="card stack-md">
        <div className="card-header">
          <div>
            <h2 style={{ marginBottom: '0.25rem' }}>{record.fullName}</h2>
            <p className="muted-text">
              {record.jobTitle} · {record.departmentName} · Joining {formatDisplayDate(record.joiningDate)}
            </p>
          </div>
          <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', flexWrap: 'wrap' }}>
            <StatusBadge
              status={
                record.status === 'Completed' || record.status === 'Approved'
                  ? 'Active'
                  : record.status === 'Rejected'
                    ? 'Rejected'
                    : 'Pending'
              }
            />
            {record.createdEmployeeId && (
              <Link to={`/employees/${record.createdEmployeeId}`} className="quick-link-chip">
                <UserCheck size={14} aria-hidden="true" />
                <span>View Employee</span>
              </Link>
            )}
          </div>
        </div>

        <div className="form-grid">
          <div>
            <span className="muted-text">Work Email</span>
            <div>{record.email}</div>
          </div>
          <div>
            <span className="muted-text">Manager</span>
            <div>{record.managerName ?? 'Unassigned'}</div>
          </div>
          <div>
            <span className="muted-text">Employment Type</span>
            <div>{record.employmentType}</div>
          </div>
          <div>
            <span className="muted-text">Location</span>
            <div>
              {record.location}, {record.country}
            </div>
          </div>
          <div>
            <span className="muted-text">Progress</span>
            <div>
              <strong>{record.completionPercent}%</strong> ({record.completedTasks}/
              {record.totalTasks} tasks)
            </div>
          </div>
        </div>

        {/* Progress Bar */}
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
              width: `${record.completionPercent}%`,
              height: '100%',
              background:
                record.completionPercent === 100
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

        {/* Workflow Actions */}
        {canManage && !isLocked && (
          <div
            style={{
              display: 'flex',
              gap: '0.75rem',
              flexWrap: 'wrap',
              alignItems: 'center',
              paddingTop: '0.5rem',
            }}
          >
            {(record.status === 'Draft' || record.status === 'Rejected') && (
              <Button
                disabled={submitApprovalMutation.isPending}
                onClick={() => {
                  setError(null);
                  setSuccess(null);
                  submitApprovalMutation.mutate();
                }}
              >
                <Send size={15} aria-hidden="true" />
                <span>
                  {submitApprovalMutation.isPending ? 'Submitting...' : 'Submit for HR Approval'}
                </span>
              </Button>
            )}

            {record.status === 'PendingApproval' && (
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

            {(record.status === 'Approved' || record.status === 'InProgress') && (
              <Button
                disabled={completeMutation.isPending || requiredIncomplete > 0}
                onClick={() => {
                  setError(null);
                  setSuccess(null);
                  completeMutation.mutate();
                }}
              >
                <UserCheck size={15} aria-hidden="true" />
                <span>
                  {completeMutation.isPending
                    ? 'Creating Employee...'
                    : requiredIncomplete > 0
                      ? `Complete (${requiredIncomplete} required task(s) left)`
                      : 'Complete & Create Employee'}
                </span>
              </Button>
            )}
          </div>
        )}
      </section>

      {/* Checklist Tasks */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Onboarding Checklist ({tasks.length})</h2>
        </div>

        {canManage && !isLocked && (
          <form className="form-grid" onSubmit={handleAddTask}>
            <label>
              <span>Task Title *</span>
              <input
                required
                value={taskTitle}
                onChange={(e) => setTaskTitle(e.target.value)}
                placeholder="Configure VPN access"
              />
            </label>
            <label>
              <span>Category</span>
              <Select
                value={taskCategory}
                options={TASK_CATEGORY_OPTIONS}
                onChange={(val) => setTaskCategory(val as OnboardingTaskCategory)}
                ariaLabel="Task category"
              />
            </label>
            <label>
              <span>Due Date</span>
              <DatePicker
                mode="single"
                value={taskDueDate}
                onChange={setTaskDueDate}
                clearable
                ariaLabel="Task due date"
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
              <span>Required for completion</span>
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
                <th>Task</th>
                <th>Category</th>
                <th>Due Date</th>
                <th>Status</th>
                {canManage && !isLocked && <th>Remove</th>}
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
                    {isLocked ? (
                      <StatusBadge
                        status={task.status === 'Completed' ? 'Active' : 'Pending'}
                      />
                    ) : (
                      <Select
                        value={task.status}
                        options={TASK_STATUS_OPTIONS}
                        onChange={(val) =>
                          updateTaskMutation.mutate({
                            taskId: task.id,
                            status: val as OnboardingTaskStatus,
                          })
                        }
                        ariaLabel={`Update status for ${task.title}`}
                        disabled={updateTaskMutation.isPending}
                      />
                    )}
                  </td>
                  {canManage && !isLocked && (
                    <td>
                      <Button
                        variant="secondary"
                        size="sm"
                        aria-label={`Delete task ${task.title}`}
                        disabled={deleteTaskMutation.isPending}
                        onClick={() => deleteTaskMutation.mutate(task.id)}
                      >
                        <Trash2 size={14} aria-hidden="true" />
                      </Button>
                    </td>
                  )}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>

      {/* Documents */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Onboarding Documents ({documents.length})</h2>
        </div>

        {canManage && !isLocked && (
          <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap', alignItems: 'center' }}>
            <input
              value={docTitle}
              onChange={(e) => setDocTitle(e.target.value)}
              placeholder="Document title (e.g., Signed Offer Letter)"
              style={{ minWidth: '240px' }}
            />
            <label className="quick-link-chip" style={{ cursor: uploading ? 'wait' : 'pointer' }}>
              <Upload size={14} aria-hidden="true" />
              <span>{uploading ? 'Uploading...' : 'Upload & Link Document'}</span>
              <input
                type="file"
                onChange={(e) => void handleDocumentUpload(e)}
                disabled={uploading}
                style={{ display: 'none' }}
              />
            </label>
          </div>
        )}

        {documents.length === 0 ? (
          <p className="muted-text">No documents linked yet.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Title</th>
                  <th>File</th>
                  <th>Category</th>
                  <th>Uploaded</th>
                </tr>
              </thead>
              <tbody>
                {documents.map((doc) => (
                  <tr key={doc.id}>
                    <td className="row-title">
                      <FileText size={14} style={{ marginRight: '0.4rem', verticalAlign: 'middle' }} />
                      {doc.title}
                    </td>
                    <td>{doc.originalFileName}</td>
                    <td>{doc.category}</td>
                    <td>{formatDisplayDate(doc.uploadedAtUtc)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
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
            <p className="muted-text">Awaiting HR approval decision.</p>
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
