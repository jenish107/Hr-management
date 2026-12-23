import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  FileText,
  Lock,
  RotateCcw,
  Send,
  Upload,
  UserPlus,
} from 'lucide-react';
import { useMemo, useState, type ChangeEvent, type SubmitEvent } from 'react';
import { Link, useParams } from 'react-router-dom';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { helpdeskService } from '../../features/helpdesk/services/helpdeskService';
import type { HelpdeskStatus } from '../../features/helpdesk/types';
import { useAuth } from '../../hooks/useAuth';
import { employeeService } from '../../services/employeeService';
import { enterpriseService } from '../../services/enterpriseService';

const STATUS_OPTIONS = [
  { value: 'Open', label: 'Open' },
  { value: 'Assigned', label: 'Assigned' },
  { value: 'InProgress', label: 'In Progress' },
  { value: 'WaitingForEmployee', label: 'Waiting For Employee' },
  { value: 'Resolved', label: 'Resolved' },
  { value: 'Closed', label: 'Closed' },
  { value: 'Reopened', label: 'Reopened' },
];

function formatDateTime(value: string): string {
  const d = new Date(value);
  return Number.isNaN(d.getTime())
    ? value
    : d.toLocaleString('en-US', {
        month: 'short',
        day: 'numeric',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
      });
}

export function HelpdeskDetailPage() {
  const { id } = useParams<{ id: string }>();
  const ticketId = Number(id);
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();

  const canManage = hasPermission('helpdesk.manage');
  const canAssign = hasPermission('helpdesk.assign');
  const canInternalNote = hasPermission('helpdesk.internal_note');

  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const [replyText, setReplyText] = useState('');
  const [internalNoteText, setInternalNoteText] = useState('');
  const [assignEmployeeId, setAssignEmployeeId] = useState('');
  const [resolutionText, setResolutionText] = useState('');
  const [uploading, setUploading] = useState(false);

  const detailQuery = useQuery({
    queryKey: queryKeys.helpdesk.detail(ticketId),
    queryFn: ({ signal }) => helpdeskService.getById(ticketId, signal),
    enabled: Number.isFinite(ticketId) && ticketId > 0,
    staleTime: STALE_TIMES.SHORT,
  });

  const employeesQuery = useQuery({
    queryKey: queryKeys.employees.list({ page: 1, pageSize: 200 }),
    queryFn: ({ signal }) => employeeService.getAll({ page: 1, pageSize: 200 }, signal),
    enabled: canAssign,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const employeeOptions = useMemo(
    () =>
      (employeesQuery.data?.items ?? []).map((emp) => ({
        value: String(emp.id),
        label: emp.fullName,
        hint: emp.jobTitle,
      })),
    [employeesQuery.data],
  );

  const invalidate = () => {
    void queryClient.invalidateQueries({ queryKey: queryKeys.helpdesk.detail(ticketId) });
    void queryClient.invalidateQueries({ queryKey: queryKeys.helpdesk.all });
  };

  const replyMutation = useMutation({
    mutationFn: () => helpdeskService.addMessage(ticketId, replyText.trim()),
    onSuccess: () => {
      setReplyText('');
      setSuccess('Reply sent.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to send reply.'),
  });

  const noteMutation = useMutation({
    mutationFn: () => helpdeskService.addInternalNote(ticketId, internalNoteText.trim()),
    onSuccess: () => {
      setInternalNoteText('');
      setSuccess('Private HR note added.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to save internal note.'),
  });

  const assignMutation = useMutation({
    mutationFn: () => helpdeskService.assign(ticketId, Number(assignEmployeeId)),
    onSuccess: (updated) => {
      setAssignEmployeeId('');
      setSuccess(`Ticket assigned to ${updated.assignedToName ?? 'HR staff'}.`);
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to assign ticket.'),
  });

  const statusMutation = useMutation({
    mutationFn: (nextStatus: HelpdeskStatus) =>
      helpdeskService.updateStatus(ticketId, nextStatus, resolutionText.trim() || undefined),
    onSuccess: (updated) => {
      setSuccess(`Ticket status updated to ${updated.status}.`);
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to update status.'),
  });

  const closeMutation = useMutation({
    mutationFn: () => helpdeskService.close(ticketId, resolutionText.trim() || undefined),
    onSuccess: () => {
      setSuccess('Ticket closed.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to close ticket.'),
  });

  const reopenMutation = useMutation({
    mutationFn: () => helpdeskService.reopen(ticketId),
    onSuccess: () => {
      setSuccess('Ticket reopened.');
      invalidate();
    },
    onError: (err) => setError(err instanceof Error ? err.message : 'Unable to reopen ticket.'),
  });

  const handleReply = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!replyText.trim()) return;
    setError(null);
    setSuccess(null);
    replyMutation.mutate();
  };

  const handleInternalNote = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!internalNoteText.trim()) return;
    setError(null);
    setSuccess(null);
    noteMutation.mutate();
  };

  const handleUploadAttachment = async (e: ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    if (!file) return;
    setError(null);
    setSuccess(null);
    setUploading(true);
    try {
      const formData = new FormData();
      formData.append('file', file);
      formData.append('title', file.name);
      formData.append('category', 'Helpdesk');
      if (detailQuery.data?.ticket.employeeId) {
        formData.append('employeeId', String(detailQuery.data.ticket.employeeId));
      }
      const doc = await enterpriseService.uploadDocument(formData);
      await helpdeskService.linkAttachment(ticketId, doc.id);
      setSuccess(`Attached "${doc.originalFileName}".`);
      invalidate();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to upload attachment.');
    } finally {
      setUploading(false);
      e.target.value = '';
    }
  };

  if (detailQuery.isLoading) {
    return <div className="state-box">Loading ticket...</div>;
  }

  if (detailQuery.isError || !detailQuery.data) {
    return (
      <div className="stack-md">
        <Breadcrumbs
          items={[
            { label: 'Dashboard', to: '/dashboard' },
            { label: 'HR Helpdesk', to: '/helpdesk' },
            { label: 'Ticket' },
          ]}
        />
        <div className="state-box state-box--error stack-md">
          <p>
            {detailQuery.error instanceof Error
              ? detailQuery.error.message
              : 'Ticket not found or access denied.'}
          </p>
          <Link to="/helpdesk" className="quick-link-chip">
            Back to Helpdesk
          </Link>
        </div>
      </div>
    );
  }

  const { ticket, messages, attachments } = detailQuery.data;
  const isClosed = ticket.status === 'Closed';

  return (
    <div className="stack-lg">
      <Breadcrumbs
        items={[
          { label: 'Dashboard', to: '/dashboard' },
          { label: 'HR Helpdesk', to: '/helpdesk' },
          { label: ticket.ticketNumber },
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

      {/* Ticket Summary Card */}
      <section className="card stack-md">
        <div className="card-header">
          <div>
            <div className="muted-text" style={{ fontSize: '0.85rem' }}>
              <code>{ticket.ticketNumber}</code> · {ticket.category} · Priority: {ticket.priority}
            </div>
            <h2 style={{ marginTop: '0.2rem' }}>{ticket.subject}</h2>
          </div>
          <div style={{ display: 'flex', gap: '0.5rem', alignItems: 'center', flexWrap: 'wrap' }}>
            <StatusBadge
              status={ticket.status === 'Resolved' || ticket.status === 'Closed' ? 'Active' : 'Pending'}
            />
            <span className="muted-text">{ticket.status}</span>
          </div>
        </div>

        <p style={{ whiteSpace: 'pre-wrap' }}>{ticket.description}</p>

        <div className="form-grid">
          <div>
            <span className="muted-text">Raised By</span>
            <div>{ticket.employeeName}</div>
          </div>
          <div>
            <span className="muted-text">Assigned To</span>
            <div>{ticket.assignedToName ?? 'Unassigned'}</div>
          </div>
          <div>
            <span className="muted-text">Created</span>
            <div>{formatDateTime(ticket.createdAtUtc)}</div>
          </div>
          <div>
            <span className="muted-text">Last Updated</span>
            <div>{formatDateTime(ticket.updatedAtUtc)}</div>
          </div>
        </div>

        {ticket.resolutionSummary && (
          <div className="state-box">
            <strong>Resolution:</strong> {ticket.resolutionSummary}
          </div>
        )}

        {/* HR Assignment & Status Controls */}
        {(canAssign || canManage || isClosed || ticket.status === 'Resolved') && (
          <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap', alignItems: 'center' }}>
            {canAssign && !isClosed && (
              <>
                <div style={{ minWidth: '200px' }}>
                  <Select
                    value={assignEmployeeId}
                    options={employeeOptions}
                    onChange={setAssignEmployeeId}
                    placeholder="Assign HR employee..."
                    ariaLabel="Assign ticket"
                  />
                </div>
                <Button
                  variant="secondary"
                  disabled={!assignEmployeeId || assignMutation.isPending}
                  onClick={() => assignMutation.mutate()}
                >
                  <UserPlus size={14} aria-hidden="true" />
                  <span>Assign</span>
                </Button>
              </>
            )}

            {canManage && (
              <>
                <div style={{ minWidth: '185px' }}>
                  <Select
                    value={ticket.status}
                    options={STATUS_OPTIONS}
                    onChange={(val) => statusMutation.mutate(val as HelpdeskStatus)}
                    ariaLabel="Update ticket status"
                    disabled={statusMutation.isPending}
                  />
                </div>
                {!isClosed && (
                  <>
                    <input
                      value={resolutionText}
                      onChange={(e) => setResolutionText(e.target.value)}
                      placeholder="Optional resolution summary"
                      style={{ minWidth: '220px' }}
                    />
                    <Button
                      disabled={closeMutation.isPending}
                      onClick={() => closeMutation.mutate()}
                    >
                      <CheckCircle2 size={14} aria-hidden="true" />
                      <span>Close Ticket</span>
                    </Button>
                  </>
                )}
              </>
            )}

            {(isClosed || ticket.status === 'Resolved') && (
              <Button
                variant="secondary"
                disabled={reopenMutation.isPending}
                onClick={() => reopenMutation.mutate()}
              >
                <RotateCcw size={14} aria-hidden="true" />
                <span>Reopen</span>
              </Button>
            )}
          </div>
        )}
      </section>

      {/* Conversation History */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Conversation ({messages.length})</h2>
        </div>

        {messages.length === 0 ? (
          <p className="muted-text">No messages yet. Start the conversation below.</p>
        ) : (
          <div className="stack-md">
            {messages.map((msg) => (
              <div
                key={msg.id}
                className="state-box"
                style={
                  msg.isInternalNote
                    ? {
                        borderLeft: '3px solid var(--warning, #f59e0b)',
                      }
                    : undefined
                }
              >
                <div
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    gap: '0.5rem',
                    marginBottom: '0.35rem',
                    fontSize: '0.85rem',
                  }}
                >
                  <strong>
                    {msg.isInternalNote && (
                      <Lock size={13} style={{ marginRight: '0.3rem', verticalAlign: 'middle' }} />
                    )}
                    {msg.senderName} ({msg.senderRole})
                    {msg.isInternalNote ? ' · Private HR Note' : ''}
                  </strong>
                  <span className="muted-text">{formatDateTime(msg.createdAtUtc)}</span>
                </div>
                <div style={{ whiteSpace: 'pre-wrap' }}>{msg.message}</div>
              </div>
            ))}
          </div>
        )}

        {!isClosed && (
          <form className="stack-md" onSubmit={handleReply}>
            <label>
              <span>Add Reply</span>
              <textarea
                rows={3}
                value={replyText}
                onChange={(e) => setReplyText(e.target.value)}
                placeholder="Write a message..."
                style={{ width: '100%', padding: '0.65rem', borderRadius: '8px' }}
              />
            </label>
            <div className="form-actions">
              <Button type="submit" disabled={!replyText.trim() || replyMutation.isPending}>
                <Send size={14} aria-hidden="true" />
                <span>{replyMutation.isPending ? 'Sending...' : 'Send Reply'}</span>
              </Button>
            </div>
          </form>
        )}

        {canInternalNote && (
          <form className="stack-md" onSubmit={handleInternalNote}>
            <label>
              <span>
                <Lock size={13} style={{ marginRight: '0.3rem', verticalAlign: 'middle' }} />
                Private HR Internal Note (never visible to employees)
              </span>
              <textarea
                rows={2}
                value={internalNoteText}
                onChange={(e) => setInternalNoteText(e.target.value)}
                placeholder="Internal investigation or escalation notes..."
                style={{ width: '100%', padding: '0.65rem', borderRadius: '8px' }}
              />
            </label>
            <div className="form-actions">
              <Button
                variant="secondary"
                type="submit"
                disabled={!internalNoteText.trim() || noteMutation.isPending}
              >
                <Lock size={14} aria-hidden="true" />
                <span>{noteMutation.isPending ? 'Saving...' : 'Add Internal Note'}</span>
              </Button>
            </div>
          </form>
        )}
      </section>

      {/* Attachments */}
      <section className="card stack-md">
        <div className="card-header">
          <h2>Attachments ({attachments.length})</h2>
          {!isClosed && (
            <label className="quick-link-chip" style={{ cursor: uploading ? 'wait' : 'pointer' }}>
              <Upload size={14} aria-hidden="true" />
              <span>{uploading ? 'Uploading...' : 'Attach File'}</span>
              <input
                type="file"
                onChange={(e) => void handleUploadAttachment(e)}
                disabled={uploading}
                style={{ display: 'none' }}
              />
            </label>
          )}
        </div>
        {attachments.length === 0 ? (
          <p className="muted-text">No attachments uploaded for this ticket.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>File</th>
                  <th>Category</th>
                  <th>Uploaded</th>
                </tr>
              </thead>
              <tbody>
                {attachments.map((doc) => (
                  <tr key={doc.id}>
                    <td className="row-title">
                      <FileText size={14} style={{ marginRight: '0.4rem', verticalAlign: 'middle' }} />
                      {doc.originalFileName}
                    </td>
                    <td>{doc.category}</td>
                    <td>{formatDateTime(doc.uploadedAtUtc)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </div>
  );
}

