import { GraduationCap } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { useAuth } from '../../hooks/useAuth';
import { api } from '../../services/api';

interface Program { id: number; title: string; category: string; trainerName: string; durationHours: number; status: string; }

export function TrainingPage() {
  const { hasPermission } = useAuth();
  const canManage = hasPermission('training.manage');
  const [programs, setPrograms] = useState<Program[]>([]);
  const [title, setTitle] = useState('');
  const [trainer, setTrainer] = useState('');

  useEffect(() => {
    let active = true;
    api.get<Program[]>('/api/training/programs').then((p) => { if (active) setPrograms(p); }).catch(() => {});
    return () => { active = false; };
  }, []);

  const handleAdd = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const created = await api.post<Program>('/api/training/programs', {
      title: title.trim(), trainerName: trainer.trim(), category: 'Technical', durationHours: 8, status: 'Active',
    });
    setPrograms((prev) => [created, ...prev]);
    setTitle('');
    setTrainer('');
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
            <div className="form-actions"><Button type="submit">Add Program</Button></div>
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

