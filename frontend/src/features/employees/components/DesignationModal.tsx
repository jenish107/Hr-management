import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { Modal } from '../../../components/common/Modal';
import { Select } from '../../../components/common/Select';
import type { Department } from '../../../types/department.types';
import type { Designation, DesignationFormValues } from '../../../types/employee.types';

interface DesignationModalProps {
  departments: Department[];
  designations: Designation[];
  isClosing?: boolean;
  onClose: () => void;
  onCreate: (payload: DesignationFormValues) => Promise<void>;
}

export function DesignationModal({
  departments,
  designations,
  isClosing = false,
  onClose,
  onCreate,
}: DesignationModalProps) {
  const [form, setForm] = useState<DesignationFormValues>({
    title: '',
    code: '',
    departmentId: departments[0]?.id ?? null,
    level: 4,
    description: '',
    isActive: true,
  });
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await onCreate({
        ...form,
        title: form.title.trim(),
        code: form.code.trim().toUpperCase(),
        description: form.description.trim(),
      });
      setForm({
        title: '',
        code: '',
        departmentId: departments[0]?.id ?? null,
        level: 4,
        description: '',
        isActive: true,
      });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to create designation.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal title="Manage Designations" isClosing={isClosing} onClose={onClose}>
      <div className="stack-md">
        <form className="form-grid" onSubmit={handleSubmit}>
          {error && <div className="form-error">{error}</div>}
          <label>
            <span>Title *</span>
            <input
              required
              placeholder="e.g. Staff Engineer"
              value={form.title}
              onChange={(e) => setForm({ ...form, title: e.target.value })}
            />
          </label>
          <label>
            <span>Code *</span>
            <input
              required
              placeholder="e.g. STF-ENG"
              value={form.code}
              onChange={(e) => setForm({ ...form, code: e.target.value })}
            />
          </label>
          <label>
            <span>Department</span>
            <Select
              value={form.departmentId ? String(form.departmentId) : ''}
              onChange={(val) => setForm({ ...form, departmentId: val ? Number(val) : null })}
              ariaLabel="Department"
              options={[
                { value: '', label: 'Company-wide' },
                ...departments.map((d) => ({ value: String(d.id), label: d.name, hint: d.code })),
              ]}
            />
          </label>
          <label>
            <span>Level (1–20)</span>
            <input
              type="number"
              min={1}
              max={20}
              value={form.level}
              onChange={(e) => setForm({ ...form, level: Number(e.target.value) || 1 })}
            />
          </label>
          <div className="form-actions">
            <Button type="submit" disabled={submitting}>
              {submitting ? 'Adding...' : 'Add Designation'}
            </Button>
          </div>
        </form>

        <div className="table-wrap" style={{ maxHeight: 240, overflowY: 'auto' }}>
          <table className="data-table">
            <thead>
              <tr>
                <th>Code</th>
                <th>Title</th>
                <th>Department</th>
                <th>Level</th>
                <th>Count</th>
              </tr>
            </thead>
            <tbody>
              {designations.map((d) => (
                <tr key={d.id}>
                  <td><code>{d.code}</code></td>
                  <td>{d.title}</td>
                  <td className="muted-text">{d.departmentName ?? 'All'}</td>
                  <td>L{d.level}</td>
                  <td>{d.employeeCount}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>

        <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
          <Button variant="secondary" onClick={onClose}>
            Close
          </Button>
        </div>
      </div>
    </Modal>
  );
}

