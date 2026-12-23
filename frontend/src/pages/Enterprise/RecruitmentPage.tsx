import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Briefcase } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { Select } from '../../components/common/Select';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import {
  enterpriseService,
  type CandidateItem,
  type JobItem,
} from '../../services/enterpriseService';

const STAGES = ['Applied', 'Screening', 'Shortlisted', 'Interview', 'Selected', 'Offer', 'Hired', 'Rejected'];

export function RecruitmentPage() {
  const queryClient = useQueryClient();
  const [jobTitle, setJobTitle] = useState('');
  const [jobDept, setJobDept] = useState('Engineering');

  const overviewQuery = useQuery({
    queryKey: [...queryKeys.recruitment.jobs, 'overview'],
    queryFn: ({ signal }) => enterpriseService.getRecruitmentOverview(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const jobs = overviewQuery.data?.jobs ?? [];
  const candidates = overviewQuery.data?.candidates ?? [];

  const createJobMutation = useMutation({
    mutationFn: (payload: {
      title: string;
      departmentName: string;
      location: string;
      openPositions: number;
      status: string;
    }) => enterpriseService.createJob(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<{ jobs: JobItem[]; candidates: CandidateItem[] }>(
        [...queryKeys.recruitment.jobs, 'overview'],
        (prev) => ({
          jobs: [created, ...(prev?.jobs ?? [])],
          candidates: prev?.candidates ?? [],
        }),
      );
      setJobTitle('');
    },
  });

  const updateStageMutation = useMutation({
    mutationFn: ({ id, stage }: { id: number; stage: string }) =>
      enterpriseService.updateCandidateStage(id, stage),
    onSuccess: (updated) => {
      queryClient.setQueryData<{ jobs: JobItem[]; candidates: CandidateItem[] }>(
        [...queryKeys.recruitment.jobs, 'overview'],
        (prev) => ({
          jobs: prev?.jobs ?? [],
          candidates: (prev?.candidates ?? []).map((c) => (c.id === updated.id ? updated : c)),
        }),
      );
    },
  });

  const handleAddJob = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    createJobMutation.mutate({
      title: jobTitle.trim(),
      departmentName: jobDept,
      location: 'Remote',
      openPositions: 1,
      status: 'Open',
    });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Recruitment' }]} />
      <section className="card stack-md">
        <h2>Post Job Opening</h2>
        <form className="form-grid" onSubmit={handleAddJob}>
          <label><span>Job Title *</span><input required value={jobTitle} onChange={(e) => setJobTitle(e.target.value)} /></label>
          <label><span>Department</span><input value={jobDept} onChange={(e) => setJobDept(e.target.value)} /></label>
          <div className="form-actions"><Button type="submit" disabled={createJobMutation.isPending}>Create Opening</Button></div>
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
                <td style={{ minWidth: 160 }}><Select value={c.stage} onChange={(s) => updateStageMutation.mutate({ id: c.id, stage: s })} options={STAGES.map((s) => ({ value: s, label: s }))} /></td>
              </tr>
            ))}
          </tbody></table></div>
        </section>
      )}
    </div>
  );
}
