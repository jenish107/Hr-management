import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { DatePicker } from '../../../components/common/DatePicker';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import type { AttendanceFormValues, AttendanceStatus } from '../../../types/attendance.types';
import type { Employee } from '../../../types/employee.types';
import { ATTENDANCE_STATUS_OPTIONS } from '../../../utils/constants';
import { getTodayIsoDate } from '../../../utils/formatDate';

interface AttendanceModalProps {
  employees: Employee[];
  defaultDate: string;
  isClosing?: boolean;
  onClose: () => void;
  onSave: (form: AttendanceFormValues) => Promise<void>;
}

export function AttendanceModal({
  employees,
  defaultDate,
  isClosing = false,
  onClose,
  onSave,
}: AttendanceModalProps) {
  const [form, setForm] = useState<AttendanceFormValues>(() => ({
    employeeId: employees[0]?.id ?? 0,
    date: defaultDate || getTodayIsoDate(),
    checkInTime: '09:00',
    checkOutTime: '17:30',
    status: 'Present',
    notes: '',
  }));
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await onSave(form);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to save attendance record.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal title="Record Attendance" isClosing={isClosing} onClose={onClose}>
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
          <span>Date *</span>
          <DatePicker
            value={form.date}
            onChange={(val) => setForm({ ...form, date: val })}
            ariaLabel="Attendance date"
          />
        </label>

        <label>
          <span>Status *</span>
          <Select
            value={form.status}
            onChange={(val) => setForm({ ...form, status: val as AttendanceStatus })}
            ariaLabel="Attendance status"
            options={ATTENDANCE_STATUS_OPTIONS.map((status) => ({
              value: status,
              label: status === 'HalfDay' ? 'Half Day' : status,
            }))}
          />
        </label>

        <label>
          <span>Check In</span>
          <input
            type="time"
            value={form.checkInTime}
            onChange={(e) => setForm({ ...form, checkInTime: e.target.value })}
          />
        </label>

        <label>
          <span>Check Out</span>
          <input
            type="time"
            value={form.checkOutTime}
            onChange={(e) => setForm({ ...form, checkOutTime: e.target.value })}
          />
        </label>

        <label className="form-span-2">
          <span>Notes</span>
          <input
            placeholder="Optional note (e.g., WFH, client visit)"
            value={form.notes}
            onChange={(e) => setForm({ ...form, notes: e.target.value })}
          />
        </label>

        <div className="form-actions">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Saving...' : 'Save Attendance'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}

