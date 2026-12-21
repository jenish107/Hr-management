import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { DatePicker } from '../../../components/common/DatePicker';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import type { Employee } from '../../../types/employee.types';
import type { CreateLeaveFormValues, LeaveType } from '../../../types/leave.types';
import { LEAVE_TYPE_OPTIONS } from '../../../utils/constants';
import { getTomorrowIsoDate } from '../../../utils/formatDate';
import { validateLeaveDates } from '../../../utils/validators';

interface LeaveRequestModalProps {
  employees: Employee[];
  isClosing?: boolean;
  onClose: () => void;
  onSubmit: (form: CreateLeaveFormValues) => Promise<void>;
}

export function LeaveRequestModal({
  employees,
  isClosing = false,
  onClose,
  onSubmit,
}: LeaveRequestModalProps) {
  const [form, setForm] = useState<CreateLeaveFormValues>(() => {
    const tomorrow = getTomorrowIsoDate();
    return {
      employeeId: employees[0]?.id ?? 0,
      leaveType: 'Annual',
      startDate: tomorrow,
      endDate: tomorrow,
      reason: '',
    };
  });
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const validationError = validateLeaveDates(form);
    if (validationError) {
      setError(validationError);
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await onSubmit(form);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to submit leave request.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal title="Submit Leave Request" isClosing={isClosing} onClose={onClose}>
      <form className="form-grid" onSubmit={handleSubmit}>
        {error && <div className="form-error">{error}</div>}

        <label>
          <span>Employee *</span>
          <Select
            value={String(form.employeeId)}
            onChange={(val) => setForm({ ...form, employeeId: Number(val) })}
            ariaLabel="Employee"
            options={employees.map((emp) => ({
              value: String(emp.id),
              label: emp.fullName,
              hint: emp.employeeCode,
            }))}
          />
        </label>

        <label>
          <span>Leave Type *</span>
          <Select
            value={form.leaveType}
            onChange={(val) => setForm({ ...form, leaveType: val as LeaveType })}
            ariaLabel="Leave type"
            options={LEAVE_TYPE_OPTIONS.map((type) => ({
              value: type,
              label: type,
            }))}
          />
        </label>

        <label className="form-span-2">
          <span>Leave Dates *</span>
          <DatePicker
            mode="range"
            value={{ start: form.startDate, end: form.endDate }}
            onChange={(range) =>
              setForm((prev) => ({
                ...prev,
                startDate: range.start,
                endDate: range.end,
              }))
            }
            ariaLabel="Leave date range"
          />
        </label>

        <label className="form-span-2">
          <span>Reason *</span>
          <textarea
            rows={3}
            required
            placeholder="Provide reason for time off..."
            value={form.reason}
            onChange={(e) => setForm({ ...form, reason: e.target.value })}
          />
        </label>

        <div className="form-actions">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Submitting...' : 'Submit Request'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}

