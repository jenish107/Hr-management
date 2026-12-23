import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Receipt } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { enterpriseService, type ExpenseItem } from '../../services/enterpriseService';

export function ExpensesPage() {
  const { user, hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canApprove = hasPermission('expense.approve');
  const [amount, setAmount] = useState(100);
  const [desc, setDesc] = useState('');
  const [category, setCategory] = useState('Travel');

  const expensesQuery = useQuery({
    queryKey: queryKeys.expenses,
    queryFn: ({ signal }) => enterpriseService.getExpenses(signal),
    staleTime: STALE_TIMES.MEDIUM,
  });

  const expenses = expensesQuery.data ?? [];

  const createMutation = useMutation({
    mutationFn: (payload: {
      employeeId: number;
      employeeName: string;
      category: string;
      amount: number;
      currency: string;
      description: string;
    }) => enterpriseService.createExpense(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<ExpenseItem[]>(queryKeys.expenses, (prev) => [
        created,
        ...(prev ?? []),
      ]);
      setDesc('');
    },
  });

  const reviewMutation = useMutation({
    mutationFn: ({ id, status }: { id: number; status: 'Approved' | 'Rejected' }) =>
      enterpriseService.reviewExpense(id, status),
    onSuccess: (updated) => {
      queryClient.setQueryData<ExpenseItem[]>(queryKeys.expenses, (prev) =>
        (prev ?? []).map((x) => (x.id === updated.id ? updated : x)),
      );
    },
  });

  const handleSubmit = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    createMutation.mutate({
      employeeId: user?.employeeId ?? 1,
      employeeName: user?.fullName ?? 'Employee',
      category,
      amount,
      currency: 'USD',
      description: desc.trim(),
    });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Expense Claims' }]} />
      <section className="card stack-md">
        <h2>Submit Expense Claim</h2>
        <form className="form-grid" onSubmit={handleSubmit}>
          <label><span>Category</span><input value={category} onChange={(e) => setCategory(e.target.value)} /></label>
          <label><span>Amount (USD)</span><input type="number" min={1} step="0.01" required value={amount} onChange={(e) => setAmount(Number(e.target.value))} /></label>
          <label className="form-full"><span>Description *</span><input required value={desc} onChange={(e) => setDesc(e.target.value)} /></label>
          <div className="form-actions"><Button type="submit" disabled={createMutation.isPending}>Submit Claim</Button></div>
        </form>
      </section>
      <section className="card">
        <div className="card-header"><h2>Expense Claims ({expenses.length})</h2></div>
        {expenses.length === 0 ? (
          <EmptyState icon={<Receipt size={26} />} title="No expense claims" description="Submitted claims and reimbursements appear here." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Employee</th><th>Category</th><th>Amount</th><th>Description</th><th>Status</th>{canApprove && <th className="text-right">Review</th>}</tr></thead><tbody>
            {expenses.map((ex) => (
              <tr key={ex.id}>
                <td>{ex.employeeName}</td><td>{ex.category}</td><td>{ex.currency} {ex.amount.toFixed(2)}</td>
                <td className="muted-text">{ex.description}</td><td><StatusBadge status={ex.status} /></td>
                {canApprove && (
                  <td className="text-right">
                    {ex.status === 'Pending' && (
                      <div style={{ display: 'inline-flex', gap: 6 }}>
                        <Button size="sm" onClick={() => reviewMutation.mutate({ id: ex.id, status: 'Approved' })}>Approve</Button>
                        <Button size="sm" variant="secondary" onClick={() => reviewMutation.mutate({ id: ex.id, status: 'Rejected' })}>Reject</Button>
                      </div>
                    )}
                  </td>
                )}
              </tr>
            ))}
          </tbody></table></div>
        )}
      </section>
    </div>
  );
}
