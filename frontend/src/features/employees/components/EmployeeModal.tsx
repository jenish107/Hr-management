import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { DatePicker } from '../../../components/common/DatePicker';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import { appConfig } from '../../../config/appConfig';
import type { Department } from '../../../types/department.types';
import type {
  Employee,
  EmployeeFormValues,
  EmployeeStatus,
} from '../../../types/employee.types';
import { EMPLOYEE_STATUS_OPTIONS } from '../../../utils/constants';
import { getTodayIsoDate } from '../../../utils/formatDate';
import { isValidEmail } from '../../../utils/validators';

interface EmployeeModalProps {
  employee: Employee | null;
  departments: Department[];
  isClosing?: boolean;
  onClose: () => void;
  onSave: (form: EmployeeFormValues) => Promise<void>;
}

function buildInitialValues(employee: Employee | null, defaultDeptId: number): EmployeeFormValues {
  if (employee) {
    return {
      firstName: employee.firstName,
      lastName: employee.lastName,
      email: employee.email,
      phone: employee.phone,
      jobTitle: employee.jobTitle,
      departmentId: employee.departmentId,
      location: employee.location,
      hireDate: employee.hireDate,
      salary: employee.salary,
      status: employee.status,
    };
  }
  return {
    firstName: '',
    lastName: '',
    email: '',
    phone: '',
    jobTitle: '',
    departmentId: defaultDeptId,
    location: appConfig.defaultLocation,
    hireDate: getTodayIsoDate(),
    salary: 90000,
    status: 'Active',
  };
}

export function EmployeeModal({
  employee,
  departments,
  isClosing = false,
  onClose,
  onSave,
}: EmployeeModalProps) {
  const [form, setForm] = useState<EmployeeFormValues>(() =>
    buildInitialValues(employee, departments[0]?.id ?? 1),
  );
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!isValidEmail(form.email)) {
      setError('Please enter a valid email address.');
      return;
    }

    setSubmitting(true);
    setError(null);
    try {
      await onSave(form);
      onClose();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to save employee.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal
      title={employee ? `Edit ${employee.fullName}` : 'Add New Employee'}
      isClosing={isClosing}
      onClose={onClose}
    >
      <form className="form-grid" onSubmit={handleSubmit}>
        {error && <div className="form-error">{error}</div>}

        <label>
          <span>First Name *</span>
          <input
            required
            value={form.firstName}
            onChange={(e) => setForm({ ...form, firstName: e.target.value })}
          />
        </label>

        <label>
          <span>Last Name *</span>
          <input
            required
            value={form.lastName}
            onChange={(e) => setForm({ ...form, lastName: e.target.value })}
          />
        </label>

        <label>
          <span>Email *</span>
          <input
            type="email"
            required
            value={form.email}
            onChange={(e) => setForm({ ...form, email: e.target.value })}
          />
        </label>

        <label>
          <span>Phone</span>
          <input
            value={form.phone}
            onChange={(e) => setForm({ ...form, phone: e.target.value })}
          />
        </label>

        <label>
          <span>Job Title *</span>
          <input
            required
            value={form.jobTitle}
            onChange={(e) => setForm({ ...form, jobTitle: e.target.value })}
          />
        </label>

        <label>
          <span>Department *</span>
          <Select
            value={String(form.departmentId)}
            onChange={(val) => setForm({ ...form, departmentId: Number(val) })}
            ariaLabel="Department"
            options={departments.map((dept) => ({
              value: String(dept.id),
              label: dept.name,
              hint: dept.code,
            }))}
          />
        </label>

        <label>
          <span>Location</span>
          <input
            value={form.location}
            onChange={(e) => setForm({ ...form, location: e.target.value })}
          />
        </label>

        <label>
          <span>Hire Date</span>
          <DatePicker
            value={form.hireDate}
            onChange={(val) => setForm({ ...form, hireDate: val })}
            ariaLabel="Hire date"
          />
        </label>

        <label>
          <span>Annual Salary (USD)</span>
          <input
            type="number"
            min={0}
            step={1000}
            required
            value={form.salary}
            onChange={(e) => setForm({ ...form, salary: Number(e.target.value) })}
          />
        </label>

        <label>
          <span>Status</span>
          <Select
            value={form.status}
            onChange={(val) => setForm({ ...form, status: val as EmployeeStatus })}
            ariaLabel="Employee status"
            options={EMPLOYEE_STATUS_OPTIONS.map((status) => ({
              value: status,
              label: status === 'OnLeave' ? 'On Leave' : status,
            }))}
          />
        </label>

        <div className="form-actions">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Saving...' : employee ? 'Save Changes' : 'Create Employee'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}

