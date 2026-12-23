import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { GraduationCap } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import {
  enterpriseService,
  type TrainingProgramItem,
} from '../../services/enterpriseService';

export function TrainingPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('training.manage');
  const [title, setTitle] = useState('');
  const [trainer, setTrainer] = useState('');

  const programsQuery = useQuery({
    queryKey: queryKeys.training.programs,
    queryFn: ({ signal }) => enterpriseService.getTrainingPrograms(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const programs = programsQuery.data ?? [];

  const createMutation = useMutation({
    mutationFn: (payload: {
      title: string;
      trainerName: string;
      category: string;
      durationHours: number;
      status: string;
    }) => enterpriseService.createTrainingProgram(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<TrainingProgramItem[]>(queryKeys.training.programs, (prev) => [
        created,
        ...(prev ?? []),
      ]);
      setTitle('');
      setTrainer('');
    },
  });

  const handleAdd = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    createMutation.mutate({
      title: title.trim(),
      trainerName: trainer.trim(),
      category: 'Technical',
      durationHours: 8,
      status: 'Active',
    });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Training & Development' }]} />
      {canManage && (
        <section className="card stack-md">
          <h2>Create Training Program</h2>
          <form className="form-grid" onSubmit={handleAdd}>
            <label><span>Program Title *</span><input required value={title} onChange={(e) => setTitle(e.target.value)} /></label>
            <label><span>Trainer Name</span><input value={trainer} onChange={(e) => setTrainer(e.target.value)} /></label>
            <div className="form-actions"><Button type="submit" disabled={createMutation.isPending}>Add Program</Button></div>
          </form>
        </section>
      )}
      <section className="card">
        <div className="card-header"><h2>Training Programs ({programs.length})</h2></div>
        {programs.length === 0 ? (
          <EmptyState icon={<GraduationCap size={26} />} title="No training programs" description="Courses and skill development programs appear here." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Title</th><th>Category</th><th>Trainer</th><th>Duration</th><th>Status</th></tr></thead><tbody>
            {programs.map((p) => (<tr key={p.id}><td className="row-title">{p.title}</td><td>{p.category}</td><td>{p.trainerName || '—'}</td><td>{p.durationHours}h</td><td>{p.status}</td></tr>))}
          </tbody></table></div>
        )}
      </section>
    </div>
  );
}
