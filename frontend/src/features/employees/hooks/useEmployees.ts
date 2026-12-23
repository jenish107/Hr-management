import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback, useMemo, useState } from 'react';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import { useDebounce } from '../../../hooks/useDebounce';
import type { EmployeeFormValues, EmployeeStatus } from '../../../types/employee.types';
import { employeeService } from '../services/employeeService';

export function useEmployees(enabled = true) {
  const queryClient = useQueryClient();

  const [page, setPage] = useState<number>(1);
  const [pageSize, setPageSizeState] = useState<number>(20);
  const [search, setSearchState] = useState<string>('');
  const [departmentFilter, setDepartmentFilterState] = useState<string>('');
  const [statusFilter, setStatusFilterState] = useState<EmployeeStatus | ''>('');

  const debouncedSearch = useDebounce(search, 250);

  const queryParams = useMemo(
    () => ({
      search: debouncedSearch,
      departmentId: departmentFilter,
      status: statusFilter,
      page,
      pageSize,
    }),
    [debouncedSearch, departmentFilter, statusFilter, page, pageSize],
  );

  const query = useQuery({
    queryKey: queryKeys.employees.list(queryParams),
    queryFn: ({ signal }) => employeeService.getAll(queryParams, signal),
    enabled,
    staleTime: STALE_TIMES.DEFAULT,
    placeholderData: keepPreviousData,
  });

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
    await queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
  }, [queryClient]);

  const createMutation = useMutation({
    mutationFn: (form: EmployeeFormValues) => employeeService.create(form),
    onSuccess: () => {
      setPage(1);
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, form }: { id: number; form: EmployeeFormValues }) =>
      employeeService.update(id, form),
    onSuccess: (_, variables) => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.detail(variables.id) });
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => employeeService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
      void queryClient.invalidateQueries({ queryKey: queryKeys.attendance.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.leaves.all });
    },
  });

  const createEmployee = useCallback(
    (form: EmployeeFormValues) => createMutation.mutateAsync(form),
    [createMutation],
  );

  const updateEmployee = useCallback(
    (id: number, form: EmployeeFormValues) => updateMutation.mutateAsync({ id, form }),
    [updateMutation],
  );

  const deleteEmployee = useCallback(
    (id: number) => deleteMutation.mutateAsync(id),
    [deleteMutation],
  );

  return {
    employees: query.data?.items ?? [],
    totalCount: query.data?.totalCount ?? 0,
    totalPages: query.data?.totalPages ?? 1,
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
    loading: query.isPending && enabled,
    error: query.error instanceof Error ? query.error.message : null,
    loadEmployees,
    createEmployee,
    updateEmployee,
    deleteEmployee,
  };
}
