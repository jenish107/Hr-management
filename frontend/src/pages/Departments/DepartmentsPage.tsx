import { Building2, Pencil, Plus, Trash2, Users } from 'lucide-react';
import { useState } from 'react';
import { Button } from '../../components/common/Button';
import { ErrorState } from '../../components/common/ErrorState';
import { SkeletonCard } from '../../components/common/Skeleton';
import { DepartmentModal } from '../../features/departments/components/DepartmentModal';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import type { Department } from '../../types/department.types';
import { formatCurrency } from '../../utils/formatDate';

export function DepartmentsPage() {
  const { departments } = useHrApp();
  const modal = useModal();
  const [editingDepartment, setEditingDepartment] = useState<Department | null>(null);

  const openCreateModal = () => {
    setEditingDepartment(null);
    modal.open();
  };

  const openEditModal = (dept: Department) => {
    setEditingDepartment(dept);
    modal.open();
  };

  const handleDelete = async (dept: Department) => {
    if (!window.confirm(`Delete department "${dept.name}"?`)) return;
    try {
      await departments.deleteDepartment(dept.id);
    } catch (err) {
      window.alert(err instanceof Error ? err.message : 'Unable to delete department.');
    }
  };

  return (
    <div className="stack-lg">
      <div className="toolbar card">
        <div>
          <strong>Organization Structure</strong>
          <p className="muted-text">Manage departments, leads, and annual budgets</p>
        </div>
        <Button onClick={openCreateModal}>
          <Plus size={16} />
          <span>New Department</span>
        </Button>
      </div>

      {departments.error && (
        <ErrorState
          title="Unable to load departments"
          message={departments.error}
          onRetry={() => void departments.loadDepartments()}
        />
      )}

      {departments.loading && departments.departments.length === 0 ? (
        <div className="cards-grid" role="status" aria-busy="true" aria-label="Loading departments">
          {Array.from({ length: 6 }).map((_, idx) => (
            <SkeletonCard key={idx} lines={3} />
          ))}
        </div>
      ) : (
        <div className="cards-grid">
          {departments.departments.map((dept) => (
            <div key={dept.id} className="card dept-card">
              <div className="dept-card-top">
                <div className="dept-badge">
                  <Building2 size={16} />
                  <span>{dept.code}</span>
                </div>
                <div className="row-actions">
                  <button
                    type="button"
                    className="icon-btn"
                    title="Edit department"
                    onClick={() => openEditModal(dept)}
                  >
                    <Pencil size={15} />
                  </button>
                  <button
                    type="button"
                    className="icon-btn icon-btn--danger"
                    title="Delete department"
                    onClick={() => void handleDelete(dept)}
                  >
                    <Trash2 size={15} />
                  </button>
                </div>
              </div>

              <h3>{dept.name}</h3>
              <p className="dept-desc">{dept.description || 'No description provided.'}</p>

              <div className="dept-metrics">
                <div>
                  <span className="muted-text">Department Lead</span>
                  <strong>{dept.managerName || 'Unassigned'}</strong>
                </div>
                <div>
                  <span className="muted-text">Annual Budget</span>
                  <strong>{formatCurrency(dept.annualBudget)}</strong>
                </div>
              </div>

              <div className="dept-footer">
                <Users size={15} />
                <span>
                  {dept.employeeCount} {dept.employeeCount === 1 ? 'employee' : 'employees'}
                </span>
              </div>
            </div>
          ))}
        </div>
      )}

      {modal.isOpen && (
        <DepartmentModal
          department={editingDepartment}
          isClosing={modal.isClosing}
          onClose={modal.close}
          onSave={async (form) => {
            if (editingDepartment) {
              await departments.updateDepartment(editingDepartment.id, form);
            } else {
              await departments.createDepartment(form);
            }
          }}
        />
      )}
    </div>
  );
}

