import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { DatePicker } from '../../../components/common/DatePicker';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import { appConfig } from '../../../config/appConfig';
import type { Department } from '../../../types/department.types';
import type {
  Designation,
  Employee,
  EmployeeFormValues,
  EmployeeStatus,
  EmploymentType,
} from '../../../types/employee.types';
import { EMPLOYEE_STATUS_OPTIONS } from '../../../utils/constants';
import { getTodayIsoDate } from '../../../utils/formatDate';
import { isValidEmail } from '../../../utils/validators';

interface EmployeeModalProps {
  employee: Employee | null;
  departments: Department[];
  designations?: Designation[];
  managers?: Employee[];
  isClosing?: boolean;
  onClose: () => void;
  onSave: (form: EmployeeFormValues) => Promise<void>;
}

const EMPLOYMENT_TYPES: { value: EmploymentType; label: string }[] = [
  { value: 'FullTime', label: 'Full-Time' },
  { value: 'PartTime', label: 'Part-Time' },
  { value: 'Contract', label: 'Contract' },
  { value: 'Intern', label: 'Intern' },
];

const CURRENCY_OPTIONS = [
  { value: 'USD', label: 'USD' },
  { value: 'EUR', label: 'EUR' },
  { value: 'GBP', label: 'GBP' },
  { value: 'INR', label: 'INR' },
  { value: 'CAD', label: 'CAD' },
];

function buildInitialValues(employee: Employee | null, defaultDeptId: number): EmployeeFormValues {
  if (employee) {
    return {
      firstName: employee.firstName,
      lastName: employee.lastName,
      email: employee.email,
      personalEmail: employee.personalEmail ?? '',
      phone: employee.phone,
      profileImageUrl: employee.profileImageUrl ?? '',
      jobTitle: employee.jobTitle,
      departmentId: employee.departmentId,
      designationId: employee.designationId ?? null,
      teamName: employee.teamName ?? '',
      branch: employee.branch ?? employee.location,
      managerId: employee.managerId ?? null,
      teamLeaderId: employee.teamLeaderId ?? null,
      employmentType: employee.employmentType ?? 'FullTime',
      location: employee.location,
      country: employee.country ?? 'United States',
      payrollCurrency: employee.payrollCurrency ?? 'USD',
      hireDate: employee.hireDate,
      probationEndDate: employee.probationEndDate ?? null,
      confirmationDate: employee.confirmationDate ?? null,
      salary: employee.salary,
      status: employee.status,
      address: employee.address,
      emergencyContacts: employee.emergencyContacts,
    };
  }
  return {
    firstName: '',
    lastName: '',
    email: '',
    personalEmail: '',
    phone: '',
    profileImageUrl: '',
    jobTitle: '',
    departmentId: defaultDeptId,
    designationId: null,
    teamName: '',
    branch: appConfig.defaultLocation,
    managerId: null,
    teamLeaderId: null,
    employmentType: 'FullTime',
    location: appConfig.defaultLocation,
    country: 'United States',
    payrollCurrency: 'USD',
    hireDate: getTodayIsoDate(),
    probationEndDate: null,
    confirmationDate: null,
    salary: 90000,
    status: 'Active',
  };
}

export function EmployeeModal({
  employee,
  departments,
  designations = [],
  managers = [],
  isClosing = false,
  onClose,
  onSave,
}: EmployeeModalProps) {
  const [form, setForm] = useState<EmployeeFormValues>(() =>
    buildInitialValues(employee, departments[0]?.id ?? 1),
  );
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const peerOptions = [
    { value: '', label: 'None' },
    ...managers
      .filter((m) => !employee || m.id !== employee.id)
      .map((m) => ({ value: String(m.id), label: m.fullName, hint: m.employeeCode })),
  ];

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
          <span>Work Email *</span>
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

        {designations.length > 0 && (
          <label>
            <span>Designation</span>
            <Select
              value={form.designationId ? String(form.designationId) : ''}
              onChange={(val) => setForm({ ...form, designationId: val ? Number(val) : null })}
              ariaLabel="Designation"
              options={[
                { value: '', label: 'Unassigned' },
                ...designations.map((d) => ({ value: String(d.id), label: d.title, hint: d.code })),
              ]}
            />
          </label>
        )}

        <label>
          <span>Employment Type</span>
          <Select
            value={form.employmentType ?? 'FullTime'}
            onChange={(val) => setForm({ ...form, employmentType: val as EmploymentType })}
            ariaLabel="Employment type"
            options={EMPLOYMENT_TYPES}
          />
        </label>

        <label>
          <span>Reporting Manager</span>
          <Select
            value={form.managerId ? String(form.managerId) : ''}
            onChange={(val) => setForm({ ...form, managerId: val ? Number(val) : null })}
            ariaLabel="Reporting manager"
            options={peerOptions}
          />
        </label>

        <label>
          <span>Team Leader</span>
          <Select
            value={form.teamLeaderId ? String(form.teamLeaderId) : ''}
            onChange={(val) => setForm({ ...form, teamLeaderId: val ? Number(val) : null })}
            ariaLabel="Team leader"
            options={peerOptions}
          />
        </label>

        <label>
          <span>Branch</span>
          <input
            value={form.branch ?? ''}
            onChange={(e) => setForm({ ...form, branch: e.target.value, location: e.target.value })}
          />
        </label>

        <label>
          <span>Team Name</span>
          <input
            value={form.teamName ?? ''}
            placeholder="e.g. Core Platform"
            onChange={(e) => setForm({ ...form, teamName: e.target.value })}
          />
        </label>

        <label>
          <span>Country</span>
          <input
            value={form.country ?? 'United States'}
            onChange={(e) => setForm({ ...form, country: e.target.value })}
          />
        </label>

        <label>
          <span>Payroll Currency</span>
          <Select
            value={form.payrollCurrency ?? 'USD'}
            onChange={(val) => setForm({ ...form, payrollCurrency: val })}
            ariaLabel="Payroll currency"
            options={CURRENCY_OPTIONS}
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
          <span>Annual Salary</span>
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
