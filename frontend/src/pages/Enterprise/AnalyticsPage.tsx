import { useQuery } from '@tanstack/react-query';
import { BarChart3, Briefcase, DollarSign, GraduationCap, Laptop, Receipt, Users } from 'lucide-react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { StatCard } from '../../components/common/StatCard';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { enterpriseService } from '../../services/enterpriseService';
import { formatCurrency } from '../../utils/formatDate';

export function AnalyticsPage() {
  const query = useQuery({
    queryKey: queryKeys.overview,
    queryFn: ({ signal }) => enterpriseService.getAnalyticsOverview(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const data = query.data;
  if (query.isPending || !data) return <div className="state-box">Loading HR analytics...</div>;
  const maxDept = Math.max(1, ...data.departmentDistribution.map((d) => d.employeeCount));

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'HR Analytics' }]} />
      <section className="stats-grid">
        <StatCard title="Employees" value={data.totalEmployees} subtitle={`${data.activeEmployees} active · ${data.probationEmployees} probation`} icon={<Users size={20} />} accent="indigo" />
        <StatCard title="Present Today" value={data.todayPresentCount} subtitle={`${data.onLeaveEmployees} on leave`} icon={<BarChart3 size={20} />} accent="emerald" />
        <StatCard title="Recruitment" value={data.openJobsCount} subtitle={`${data.totalCandidatesCount} candidates`} icon={<Briefcase size={20} />} accent="sky" />
        <StatCard title="Training" value={data.trainingProgramsCount} subtitle={`${data.completedTrainingsCount} completed`} icon={<GraduationCap size={20} />} accent="amber" />
        <StatCard title="Assets" value={data.totalAssetsCount} subtitle={`${data.assignedAssetsCount} assigned`} icon={<Laptop size={20} />} accent="indigo" />
        <StatCard title="Expenses" value={data.pendingExpensesCount} subtitle={`${formatCurrency(data.approvedExpensesTotal)} approved`} icon={<Receipt size={20} />} accent="rose" />
        {data.totalAnnualPayroll !== null && (
          <StatCard title="Annual Payroll" value={formatCurrency(data.totalAnnualPayroll)} subtitle="Authorized view" icon={<DollarSign size={20} />} accent="emerald" />
        )}
      </section>
      <section className="card">
        <div className="card-header"><h2>Department Distribution</h2><span className="muted-text">{data.totalDepartments} departments</span></div>
        <div className="bar-list">
          {data.departmentDistribution.map((d) => (
            <div key={d.departmentId} className="bar-item">
              <div className="bar-meta"><span><strong>{d.departmentName}</strong> ({d.code})</span><span>{d.employeeCount}</span></div>
              <div className="bar-track"><div className="bar-fill" style={{ width: `${Math.round((d.employeeCount / maxDept) * 100)}%` }} /></div>
            </div>
          ))}
        </div>
      </section>
    </div>
  );
}
