import { Receipt } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { useAuth } from '../../hooks/useAuth';
import { api } from '../../services/api';

interface Expense { id: number; employeeName: string; category: string; amount: number; currency: string; description: string; status: string; }

export function ExpensesPage() {
  const { user, hasPermission } = useAuth();
  const canApprove = hasPermission('expense.approve');
  const [expenses, setExpenses] = useState<Expense[]>([]);
  const [amount, setAmount] = useState(100);
  const [desc, setDesc] = useState('');
  const [category, setCategory] = useState('Travel');

  useEffect(() => {
    let active = true;
    api.get<Expense[]>('/api/expenses').then((e) => { if (active) setExpenses(e); }).catch(() => {});
    return () => { active = false; };
  }, []);

  const handleSubmit = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const created = await api.post<Expense>('/api/expenses', {
      employeeId: user?.employeeId ?? 1, employeeName: user?.fullName ?? 'Employee',
      category, amount, currency: 'USD', description: desc.trim(),
    });
    setExpenses((prev) => [created, ...prev]);
    setDesc('');
  };

  const handleReview = async (id: number, status: 'Approved' | 'Rejected') => {
    const updated = await api.patch<Expense>(`/api/expenses/${id}/review?status=${status}`, {});
    setExpenses((prev) => prev.map((x) => (x.id === id ? updated : x)));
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
          <div className="form-actions"><Button type="submit">Submit Claim</Button></div>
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
                        <Button size="sm" onClick={() => void handleReview(ex.id, 'Approved')}>Approve</Button>
                        <Button size="sm" variant="secondary" onClick={() => void handleReview(ex.id, 'Rejected')}>Reject</Button>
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

