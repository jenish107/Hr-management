import { useCallback, useEffect, useState } from 'react';
import { useDebounce } from '../../../hooks/useDebounce';
import type {
  Employee,
  EmployeeFormValues,
  EmployeeStatus,
} from '../../../types/employee.types';
import { employeeService } from '../services/employeeService';

export function useEmployees() {
  const [employees, setEmployees] = useState<Employee[]>([]);
  const [totalCount, setTotalCount] = useState<number>(0);
  const [totalPages, setTotalPages] = useState<number>(1);
  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSizeState] = useState<number>(20);

  const [search, setSearchState] = useState<string>('');
  const [departmentFilter, setDepartmentFilterState] = useState<string>('');
  const [statusFilter, setStatusFilterState] = useState<EmployeeStatus | ''>('');
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<string | null>(null);
  const [reloadTick, setReloadTick] = useState(0);

  const debouncedSearch = useDebounce(search, 250);

  useEffect(() => {
    let active = true;
    employeeService
      .getAll({
        search: debouncedSearch,
        departmentId: departmentFilter,
        status: statusFilter,
        page,
        pageSize,
      })
      .then((data) => {
        if (!active) return;
        setEmployees(data.items);
        setTotalCount(data.totalCount);
        setTotalPages(data.totalPages);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Failed to load employees.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [debouncedSearch, departmentFilter, statusFilter, page, pageSize, reloadTick]);

  const setSearch = useCallback((val: string) => {
    setSearchState(val);
    setPage(1);
  }, []);

  const setDepartmentFilter = useCallback((val: string) => {
    setDepartmentFilterState(val);
    setPage(1);
  }, []);

  const setStatusFilter = useCallback((val: EmployeeStatus | '') => {
    setStatusFilterState(val);
    setPage(1);
  }, []);

  const setPageSize = useCallback((nextSize: number) => {
    setPageSizeState(nextSize);
    setPage(1);
  }, []);

  const loadEmployees = useCallback(async () => {
    setLoading(true);
    setError(null);
    setReloadTick((t) => t + 1);
  }, []);

  const createEmployee = useCallback(
    async (form: EmployeeFormValues) => {
      const created = await employeeService.create(form);
      setPage(1);
      await loadEmployees();
      return created;
    },
    [loadEmployees],
  );

  const updateEmployee = useCallback(
    async (id: number, form: EmployeeFormValues) => {
      const updated = await employeeService.update(id, form);
      await loadEmployees();
      return updated;
    },
    [loadEmployees],
  );

  const deleteEmployee = useCallback(
    async (id: number) => {
      await employeeService.remove(id);
      await loadEmployees();
    },
    [loadEmployees],
  );

  return {
    employees,
    totalCount,
    totalPages,
    page,
    setPage,
    pageSize,
    setPageSize,
    search,
    setSearch,
    departmentFilter,
    setDepartmentFilter,
    statusFilter,
    setStatusFilter,
    loading,
    error,
    loadEmployees,
    createEmployee,
    updateEmployee,
    deleteEmployee,
  };
}
