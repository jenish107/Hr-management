import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { DatePicker } from '../../../components/common/DatePicker';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import type {
  Employee,
  EmployeeLifecyclePayload,
  LifecycleAction,
} from '../../../types/employee.types';
import { getTodayIsoDate } from '../../../utils/formatDate';

interface LifecycleModalProps {
  employee: Employee;
  isClosing?: boolean;
  onClose: () => void;
  onSubmit: (payload: EmployeeLifecyclePayload) => Promise<void>;
}

const ACTION_OPTIONS: { value: LifecycleAction; label: string; hint: string }[] = [
  { value: 'Confirm', label: 'Confirm Employment', hint: 'Probation → Active' },
  { value: 'Resign', label: 'Record Resignation', hint: 'Status → Resigned' },
  { value: 'Terminate', label: 'Record Termination', hint: 'Status → Terminated' },
  { value: 'Activate', label: 'Reactivate', hint: 'Status → Active' },
  { value: 'Deactivate', label: 'Deactivate / Archive', hint: 'Status → Inactive' },
];

export function LifecycleModal({
  employee,
  isClosing = false,
  onClose,
  onSubmit,
}: LifecycleModalProps) {
  const defaultAction: LifecycleAction = employee.status === 'Probation' ? 'Confirm' : 'Resign';
  const [action, setAction] = useState<LifecycleAction>(defaultAction);
  const [effectiveDate, setEffectiveDate] = useState(getTodayIsoDate());
  const [reason, setReason] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await onSubmit({ action, effectiveDate, reason: reason.trim() || undefined });
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to transition lifecycle.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal title={`Lifecycle Action — ${employee.fullName}`} isClosing={isClosing} onClose={onClose}>
      <form className="form-grid" onSubmit={handleSubmit}>
        {error && <div className="form-error">{error}</div>}

        <label className="form-full">
          <span>Action</span>
          <Select
            value={action}
            onChange={(val) => setAction(val as LifecycleAction)}
            ariaLabel="Lifecycle action"
            options={ACTION_OPTIONS}
          />
        </label>

        <label className="form-full">
          <span>Effective Date</span>
          <DatePicker
            value={effectiveDate}
            onChange={setEffectiveDate}
            ariaLabel="Effective date"
          />
        </label>

        <label className="form-full">
          <span>Reason / Notes</span>
          <textarea
            rows={3}
            placeholder="Optional reason or remarks (recorded in activity history)"
            value={reason}
            onChange={(e) => setReason(e.target.value)}
          />
        </label>

        <div className="form-actions">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Updating...' : 'Apply Lifecycle Change'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}

