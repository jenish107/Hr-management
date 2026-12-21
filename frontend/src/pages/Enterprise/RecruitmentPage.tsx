import { Briefcase } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { Select } from '../../components/common/Select';
import { api } from '../../services/api';

interface Job { id: number; title: string; departmentName: string; location: string; openPositions: number; status: string; }
interface Candidate { id: number; jobOpeningId: number; fullName: string; email: string; stage: string; }

const STAGES = ['Applied', 'Screening', 'Shortlisted', 'Interview', 'Selected', 'Offer', 'Hired', 'Rejected'];

export function RecruitmentPage() {
  const [jobs, setJobs] = useState<Job[]>([]);
  const [candidates, setCandidates] = useState<Candidate[]>([]);
  const [jobTitle, setJobTitle] = useState('');
  const [jobDept, setJobDept] = useState('Engineering');

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<Job[]>('/api/recruitment/jobs').catch(() => []),
      api.get<Candidate[]>('/api/recruitment/candidates').catch(() => []),
    ]).then(([j, c]) => { if (active) { setJobs(j); setCandidates(c); } });
    return () => { active = false; };
  }, []);

  const handleAddJob = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const created = await api.post<Job>('/api/recruitment/jobs', {
      title: jobTitle.trim(), departmentName: jobDept, location: 'Remote', openPositions: 1, status: 'Open',
    });
    setJobs((prev) => [created, ...prev]);
    setJobTitle('');
  };

  const updateStage = async (id: number, stage: string) => {
    const updated = await api.patch<Candidate>(`/api/recruitment/candidates/${id}/stage?stage=${stage}`, {});
    setCandidates((prev) => prev.map((c) => (c.id === id ? updated : c)));
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Recruitment' }]} />
      <section className="card stack-md">
        <h2>Post Job Opening</h2>
        <form className="form-grid" onSubmit={handleAddJob}>
          <label><span>Job Title *</span><input required value={jobTitle} onChange={(e) => setJobTitle(e.target.value)} /></label>
          <label><span>Department</span><input value={jobDept} onChange={(e) => setJobDept(e.target.value)} /></label>
          <div className="form-actions"><Button type="submit">Create Opening</Button></div>
        </form>
      </section>
      <section className="card">
        <div className="card-header"><h2>Open Positions ({jobs.length})</h2></div>
        {jobs.length === 0 ? (
          <EmptyState icon={<Briefcase size={26} />} title="No open positions" description="Create a job opening to start tracking candidates." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Title</th><th>Department</th><th>Location</th><th>Positions</th><th>Status</th></tr></thead><tbody>
            {jobs.map((j) => (<tr key={j.id}><td className="row-title">{j.title}</td><td>{j.departmentName}</td><td>{j.location}</td><td>{j.openPositions}</td><td>{j.status}</td></tr>))}
          </tbody></table></div>
        )}
      </section>
      {candidates.length > 0 && (
        <section className="card">
          <div className="card-header"><h2>Candidate Pipeline ({candidates.length})</h2></div>
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Candidate</th><th>Email</th><th>Stage</th></tr></thead><tbody>
            {candidates.map((c) => (
              <tr key={c.id}><td className="row-title">{c.fullName}</td><td>{c.email}</td>
                <td style={{ minWidth: 160 }}><Select value={c.stage} onChange={(s) => void updateStage(c.id, s)} options={STAGES.map((s) => ({ value: s, label: s }))} /></td>
              </tr>
            ))}
          </tbody></table></div>
        </section>
      )}
    </div>
  );
}

