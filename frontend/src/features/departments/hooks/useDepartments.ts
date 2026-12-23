import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useCallback } from 'react';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import type { DepartmentFormValues } from '../../../types/department.types';
import { departmentService } from '../services/departmentService';

export function useDepartments(enabled = true) {
  const queryClient = useQueryClient();

  const query = useQuery({
    queryKey: queryKeys.departments.all,
    queryFn: ({ signal }) => departmentService.getAll(signal),
    enabled,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const loadDepartments = useCallback(async () => {
    if (!enabled) return;
    await queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
  }, [enabled, queryClient]);

  const createMutation = useMutation({
    mutationFn: (form: DepartmentFormValues) => departmentService.create(form),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const updateMutation = useMutation({
    mutationFn: ({ id, form }: { id: number; form: DepartmentFormValues }) =>
      departmentService.update(id, form),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.employees.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => departmentService.remove(id),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: queryKeys.departments.all });
      void queryClient.invalidateQueries({ queryKey: queryKeys.dashboard.summary });
    },
  });

  const createDepartment = useCallback(
    (form: DepartmentFormValues) => createMutation.mutateAsync(form),
    [createMutation],
  );

  const updateDepartment = useCallback(
    (id: number, form: DepartmentFormValues) => updateMutation.mutateAsync({ id, form }),
    [updateMutation],
  );

  const deleteDepartment = useCallback(
    (id: number) => deleteMutation.mutateAsync(id),
    [deleteMutation],
  );

  return {
    departments: query.data ?? [],
    loading: query.isPending && enabled,
    error: query.error instanceof Error ? query.error.message : null,
    loadDepartments,
    createDepartment,
    updateDepartment,
    deleteDepartment,
  };
}
