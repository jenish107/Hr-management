import { useState, type SubmitEvent } from 'react';
import { Button } from '../../../components/common/Button';
import { Modal } from '../../../components/common/Modal';
import type { Department, DepartmentFormValues } from '../../../types/department.types';

interface DepartmentModalProps {
  department: Department | null;
  isClosing?: boolean;
  onClose: () => void;
  onSave: (form: DepartmentFormValues) => Promise<void>;
}

function buildInitialValues(department: Department | null): DepartmentFormValues {
  if (department) {
    return {
      name: department.name,
      code: department.code,
      description: department.description,
      managerName: department.managerName,
      annualBudget: department.annualBudget,
    };
  }
  return {
    name: '',
    code: '',
    description: '',
    managerName: '',
    annualBudget: 250000,
  };
}

export function DepartmentModal({
  department,
  isClosing = false,
  onClose,
  onSave,
}: DepartmentModalProps) {
  const [form, setForm] = useState<DepartmentFormValues>(() => buildInitialValues(department));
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
      setError(err instanceof Error ? err.message : 'Unable to save department.');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <Modal
      title={department ? `Edit ${department.name}` : 'Create Department'}
      isClosing={isClosing}
      onClose={onClose}
    >
      <form className="form-grid" onSubmit={handleSubmit}>
        {error && <div className="form-error">{error}</div>}

        <label>
          <span>Department Name *</span>
          <input
            required
            value={form.name}
            onChange={(e) => setForm({ ...form, name: e.target.value })}
          />
        </label>

        <label>
          <span>Code *</span>
          <input
            required
            maxLength={16}
            placeholder="e.g. ENG"
            value={form.code}
            onChange={(e) => setForm({ ...form, code: e.target.value.toUpperCase() })}
          />
        </label>

        <label>
          <span>Manager Name</span>
          <input
            value={form.managerName}
            onChange={(e) => setForm({ ...form, managerName: e.target.value })}
          />
        </label>

        <label>
          <span>Annual Budget (USD)</span>
          <input
            type="number"
            min={0}
            step={10000}
            required
            value={form.annualBudget}
            onChange={(e) => setForm({ ...form, annualBudget: Number(e.target.value) })}
          />
        </label>

        <label className="form-span-2">
          <span>Description</span>
          <textarea
            rows={3}
            value={form.description}
            onChange={(e) => setForm({ ...form, description: e.target.value })}
          />
        </label>

        <div className="form-actions">
          <Button variant="secondary" onClick={onClose}>
            Cancel
          </Button>
          <Button type="submit" disabled={submitting}>
            {submitting ? 'Saving...' : department ? 'Save Changes' : 'Create Department'}
          </Button>
        </div>
      </form>
    </Modal>
  );
}

