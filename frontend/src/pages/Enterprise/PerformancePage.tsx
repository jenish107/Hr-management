import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Target } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { enterpriseService, type GoalItem, type ReviewItem } from '../../services/enterpriseService';

export function PerformancePage() {
  const { user } = useAuth();
  const queryClient = useQueryClient();
  const [title, setTitle] = useState('');
  const [period, setPeriod] = useState('Q1 2026');
  const [error, setError] = useState<string | null>(null);

  const overviewQuery = useQuery({
    queryKey: [...queryKeys.performance.goals, 'overview'],
    queryFn: ({ signal }) => enterpriseService.getPerformanceOverview(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const goals = overviewQuery.data?.goals ?? [];
  const reviews = overviewQuery.data?.reviews ?? [];

  const createGoalMutation = useMutation({
    mutationFn: (payload: {
      employeeId: number;
      title: string;
      period: string;
      progressPercent: number;
      status: string;
    }) => enterpriseService.createGoal(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<{ goals: GoalItem[]; reviews: ReviewItem[] }>(
        [...queryKeys.performance.goals, 'overview'],
        (prev) => ({
          goals: [created, ...(prev?.goals ?? [])],
          reviews: prev?.reviews ?? [],
        }),
      );
      setTitle('');
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to create goal.');
    },
  });

  const handleAddGoal = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    createGoalMutation.mutate({
      employeeId: user?.employeeId ?? 1,
      title: title.trim(),
      period,
      progressPercent: 0,
      status: 'InProgress',
    });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Performance' }]} />
      {error && <div className="state-box state-box--error">{error}</div>}
      <section className="card stack-md">
        <h2>Add Employee Goal / KPI</h2>
        <form className="form-grid" onSubmit={handleAddGoal}>
          <label><span>Goal Title *</span><input required value={title} onChange={(e) => setTitle(e.target.value)} placeholder="e.g. Ship v2 API" /></label>
          <label><span>Period</span><input value={period} onChange={(e) => setPeriod(e.target.value)} /></label>
          <div className="form-actions"><Button type="submit" disabled={createGoalMutation.isPending}>Add Goal</Button></div>
        </form>
      </section>
      <section className="card">
        <div className="card-header"><h2>Goals &amp; Reviews</h2><span className="muted-text">{goals.length} goals · {reviews.length} reviews</span></div>
        {goals.length === 0 ? (
          <EmptyState icon={<Target size={26} />} title="No goals recorded" description="Create goals and KPIs to track employee performance." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Title</th><th>Period</th><th>Progress</th><th>Status</th></tr></thead><tbody>
            {goals.map((g) => (<tr key={g.id}><td className="row-title">{g.title}</td><td>{g.period}</td><td>{g.progressPercent}%</td><td><StatusBadge status={g.status === 'InProgress' ? 'Pending' : 'Approved'} /></td></tr>))}
          </tbody></table></div>
        )}
      </section>
    </div>
  );
}
