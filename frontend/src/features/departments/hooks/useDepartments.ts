import { useCallback, useEffect, useState } from 'react';
import type { Department, DepartmentFormValues } from '../../../types/department.types';
import { departmentService } from '../services/departmentService';

export function useDepartments(enabled = true) {
  const [departments, setDepartments] = useState<Department[]>([]);
  const [loading, setLoading] = useState<boolean>(enabled);
  const [error, setError] = useState<string | null>(null);
  const [reloadTick, setReloadTick] = useState(0);

  useEffect(() => {
    if (!enabled) return;

    let active = true;
    departmentService
      .getAll()
      .then((data) => {
        if (!active) return;
        setDepartments(data);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Failed to load departments.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [enabled, reloadTick]);

  const loadDepartments = useCallback(async () => {
    if (!enabled) return;
    setLoading(true);
    setError(null);
    setReloadTick((t) => t + 1);
  }, [enabled]);

  const createDepartment = useCallback(
    async (form: DepartmentFormValues) => {
      const created = await departmentService.create(form);
      await loadDepartments();
      return created;
    },
    [loadDepartments],
  );

  const updateDepartment = useCallback(
    async (id: number, form: DepartmentFormValues) => {
      const updated = await departmentService.update(id, form);
      await loadDepartments();
      return updated;
    },
    [loadDepartments],
  );

  const deleteDepartment = useCallback(
    async (id: number) => {
      await departmentService.remove(id);
      await loadDepartments();
    },
    [loadDepartments],
  );

  return {
    departments,
    loading,
    error,
    loadDepartments,
    createDepartment,
    updateDepartment,
    deleteDepartment,
  };
}

