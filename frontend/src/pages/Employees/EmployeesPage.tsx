import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Briefcase, ChevronLeft, ChevronRight, Download, Pencil, Plus, Search, Trash2 } from 'lucide-react';
import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { ErrorState } from '../../components/common/ErrorState';
import { TableLoader } from '../../components/common/Loading';
import { Select } from '../../components/common/Select';
import { SkeletonTable } from '../../components/common/Skeleton';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { DesignationModal } from '../../features/employees/components/DesignationModal';
import { EmployeeModal } from '../../features/employees/components/EmployeeModal';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import { employeeService } from '../../services/employeeService';
import type { Designation, Employee, EmployeeStatus } from '../../types/employee.types';
import { EMPLOYEE_STATUS_OPTIONS } from '../../utils/constants';
import { formatCurrency } from '../../utils/formatDate';

const PAGE_SIZE_OPTIONS = [
  { value: '10', label: '10 / page' },
  { value: '20', label: '20 / page' },
  { value: '50', label: '50 / page' },
  { value: '100', label: '100 / page' },
];

function buildPageNumbers(current: number, total: number): (number | 'ellipsis')[] {
  if (total <= 7) {
    return Array.from({ length: total }, (_, idx) => idx + 1);
  }
  const pages: (number | 'ellipsis')[] = [1];
  const start = Math.max(2, current - 1);
  const end = Math.min(total - 1, current + 1);
  if (start > 2) pages.push('ellipsis');
  for (let p = start; p <= end; p++) pages.push(p);
  if (end < total - 1) pages.push('ellipsis');
  pages.push(total);
  return pages;
}

export function EmployeesPage() {
  const { hasPermission } = useAuth();
  const canCreate = hasPermission('employee.create');
  const canEdit = hasPermission('employee.update');
  const canArchive = hasPermission('employee.archive');
  const canViewDepts = hasPermission('department.view');
  const canManageDepts = hasPermission('department.manage');
  const canViewSalary = hasPermission('employee.salary.view');

  const { employees, departments } = useHrApp();
  const queryClient = useQueryClient();
  const modal = useModal();
  const desigModal = useModal();
  const [editingEmployee, setEditingEmployee] = useState<Employee | null>(null);
  const [exporting, setExporting] = useState(false);

  const designationsQuery = useQuery({
    queryKey: queryKeys.designations.all,
    queryFn: ({ signal }) => employeeService.getDesignations(undefined, signal),
    staleTime: STALE_TIMES.STATIC,
  });

  const designations = designationsQuery.data ?? [];

  const pageNumbers = useMemo(
    () => buildPageNumbers(employees.page, employees.totalPages),
    [employees.page, employees.totalPages],
  );

  const rangeStart =
    employees.totalCount === 0 ? 0 : (employees.page - 1) * employees.pageSize + 1;
  const rangeEnd = Math.min(employees.totalCount, employees.page * employees.pageSize);

  const openCreateModal = () => {
    setEditingEmployee(null);
    modal.open();
  };

  const openEditModal = (emp: Employee) => {
    setEditingEmployee(emp);
    modal.open();
  };

  const handleExport = async () => {
    setExporting(true);
    try {
      await employeeService.exportCsv({
        search: employees.search,
        departmentId: employees.departmentFilter,
        status: employees.statusFilter,
      });
    } catch (err) {
      window.alert(err instanceof Error ? err.message : 'Unable to export CSV.');
    } finally {
      setExporting(false);
    }
  };

  const handleDelete = async (emp: Employee) => {
    if (!window.confirm(`Archive ${emp.fullName} (${emp.employeeCode})? Historical records will be preserved.`)) {
      return;
    }
    try {
      await employees.deleteEmployee(emp.id);
    } catch (err) {
      window.alert(err instanceof Error ? err.message : 'Unable to archive employee.');
    }
  };

  return (
    <div className="stack-lg">
      <div className="toolbar card">
        <div className="toolbar-filters">
          <div className="input-with-icon">
            <Search size={16} />
            <input
              type="text"
              placeholder="Search name, email, code, or role..."
              value={employees.search}
              onChange={(e) => employees.setSearch(e.target.value)}
            />
          </div>

          {canViewDepts && (
            <Select
              className="filter-select"
              value={employees.departmentFilter}
              onChange={employees.setDepartmentFilter}
              ariaLabel="Filter by department"
              options={[
                { value: '', label: 'All Departments' },
                ...departments.departments.map((dept) => ({
                  value: String(dept.id),
                  label: dept.name,
                  hint: dept.code,
                })),
              ]}
            />
          )}

          <Select
            className="filter-select"
            value={employees.statusFilter}
            onChange={(val) => employees.setStatusFilter(val as EmployeeStatus | '')}
            ariaLabel="Filter by status"
            options={[
              { value: '', label: 'All Statuses' },
              ...EMPLOYEE_STATUS_OPTIONS.map((status) => ({
                value: status,
                label: status === 'OnLeave' ? 'On Leave' : status,
              })),
            ]}
          />
        </div>

        <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
          <Button
            variant="secondary"
            loading={exporting}
            loadingText="Exporting..."
            onClick={() => void handleExport()}
          >
            <Download size={15} />
            <span>Export CSV</span>
          </Button>
          {canManageDepts && (
            <Button variant="secondary" onClick={desigModal.open}>
              <Briefcase size={15} />
              <span>Designations</span>
            </Button>
          )}
          {canCreate && (
            <Button onClick={openCreateModal}>
              <Plus size={16} />
              <span>Add Employee</span>
            </Button>
          )}
        </div>
      </div>

      {employees.error && (
        <ErrorState
          title="Unable to load employees"
          message={employees.error}
          onRetry={() => void employees.loadEmployees()}
        />
      )}

      <div className="card">
        <div className="card-header">
          <h2>Employee Directory</h2>
          <span className="muted-text">
            {employees.totalCount === 0
              ? '0 records'
              : `Showing ${rangeStart.toLocaleString()}–${rangeEnd.toLocaleString()} of ${employees.totalCount.toLocaleString()}`}
          </span>
        </div>

        {employees.loading && employees.employees.length === 0 ? (
          <SkeletonTable rows={8} columns={canViewSalary ? 7 : 6} showAvatar label="Loading employees" />
        ) : employees.employees.length === 0 ? (
          <EmptyState
            icon={<Search size={22} />}
            title="No employees found"
            description="No employees match the current search and filter criteria."
          />
        ) : (
          <TableLoader loading={employees.loading} label="Updating directory...">
            <div className="table-wrap table-wrap--scrollable">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Employee</th>
                    <th>Role &amp; Branch</th>
                    {canViewDepts && <th>Department</th>}
                    {canViewSalary && <th>Salary</th>}
                    <th>Status</th>
                    {(canEdit || canArchive) && <th className="text-right">Actions</th>}
                  </tr>
                </thead>
                <tbody>
                  {employees.employees.map((emp) => (
                    <tr key={emp.id}>
                      <td><code>{emp.employeeCode}</code></td>
                      <td>
                        <div className="employee-cell">
                          <div className="avatar avatar--sm" aria-hidden="true">
                            {emp.fullName
                              .trim()
                              .split(/\s+/)
                              .slice(0, 2)
                              .map((p) => p[0] ?? '')
                              .join('')
                              .toUpperCase()}
                          </div>
                          <div style={{ minWidth: 0 }}>
                            <Link
                              to={`/employees/${emp.id}`}
                              className="row-title"
                              style={{ color: 'var(--text)', textDecoration: 'none' }}
                            >
                              {emp.fullName}
                            </Link>
                            <div className="muted-text">{emp.email}</div>
                          </div>
                        </div>
                      </td>
                      <td>
                        <div>{emp.designationTitle ?? emp.jobTitle}</div>
                        <div className="muted-text">{emp.branch ?? emp.location}</div>
                      </td>
                      {canViewDepts && <td>{emp.departmentName}</td>}
                      {canViewSalary && <td>{formatCurrency(emp.salary)}</td>}
                      <td><StatusBadge status={emp.status} /></td>
                      {(canEdit || canArchive) && (
                        <td className="text-right">
                          <div className="row-actions">
                            {canEdit && (
                              <button
                                type="button"
                                className="icon-btn"
                                title="Edit employee"
                                onClick={() => openEditModal(emp)}
                              >
                                <Pencil size={15} />
                              </button>
                            )}
                            {canArchive && (
                              <button
                                type="button"
                                className="icon-btn icon-btn--danger"
                                title="Archive employee"
                                onClick={() => void handleDelete(emp)}
                              >
                                <Trash2 size={15} />
                              </button>
                            )}
                          </div>
                        </td>
                      )}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <div className="pagination-bar">
              <div className="pagination-size">
                <span>Rows:</span>
                <Select
                  className="page-size-select"
                  value={String(employees.pageSize)}
                  onChange={(val) => employees.setPageSize(Number(val))}
                  ariaLabel="Rows per page"
                  options={PAGE_SIZE_OPTIONS}
                />
              </div>

              <div className="pagination-controls" aria-label="Employee pagination">
                <button
                  type="button"
                  className="page-btn"
                  disabled={employees.page <= 1}
                  onClick={() => employees.setPage(employees.page - 1)}
                  aria-label="Previous page"
                >
                  <ChevronLeft size={15} />
                </button>

                {pageNumbers.map((item, idx) =>
                  item === 'ellipsis' ? (
                    <span key={`ellipsis-${idx}`} className="page-ellipsis">
                      …
                    </span>
                  ) : (
                    <button
                      key={item}
                      type="button"
                      className={`page-btn ${employees.page === item ? 'page-btn--active' : ''}`}
                      onClick={() => employees.setPage(item)}
                      aria-current={employees.page === item ? 'page' : undefined}
                    >
                      {item}
                    </button>
                  ),
                )}

                <button
                  type="button"
                  className="page-btn"
                  disabled={employees.page >= employees.totalPages}
                  onClick={() => employees.setPage(employees.page + 1)}
                  aria-label="Next page"
                >
                  <ChevronRight size={15} />
                </button>
              </div>
            </div>
          </TableLoader>
        )}
      </div>

      {(canCreate || canEdit) && modal.isOpen && (
        <EmployeeModal
          employee={editingEmployee}
          departments={departments.departments}
          designations={designations}
          managers={employees.employees}
          isClosing={modal.isClosing}
          onClose={modal.close}
          onSave={async (form) => {
            if (editingEmployee) {
              await employees.updateEmployee(editingEmployee.id, form);
            } else {
              await employees.createEmployee(form);
            }
          }}
        />
      )}

      {canManageDepts && desigModal.isOpen && (
        <DesignationModal
          departments={departments.departments}
          designations={designations}
          isClosing={desigModal.isClosing}
          onClose={desigModal.close}
          onCreate={async (payload) => {
            const created = await employeeService.createDesignation(payload);
            queryClient.setQueryData<Designation[]>(queryKeys.designations.all, (prev) => [
              ...(prev ?? []),
              created,
            ]);
          }}
        />
      )}
    </div>
  );
}
