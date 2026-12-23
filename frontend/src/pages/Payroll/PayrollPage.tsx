import { useQuery, useQueryClient } from '@tanstack/react-query';
import { CheckCircle2, DollarSign, FileText, Globe, Play } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { env } from '../../config/env';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { api, getStoredToken } from '../../services/api';

type PayrollTab = 'runs' | 'payslips' | 'rules' | 'rates';

interface PayrollRun {
  id: number;
  periodCode: string;
  year: number;
  month: number;
  payFrequency: string;
  baseCurrency: string;
  status: string;
  totalGrossBaseCurrency: number;
  totalNetBaseCurrency: number;
  totalTaxBaseCurrency: number;
  itemCount: number;
}

interface PayrollItem {
  id: number;
  payrollRunId: number;
  employeeCode: string;
  employeeName: string;
  country: string;
  currency: string;
  exchangeRateUsed: number;
  exchangeRateSource: string;
  baseSalary: number;
  overtimePay: number;
  unpaidLeaveDeduction: number;
  grossSalary: number;
  taxAmount: number;
  statutoryContribution: number;
  netSalary: number;
  isFinalized: boolean;
}

interface PayrollRule {
  id: number;
  country: string;
  currency: string;
  effectiveDate: string;
  payFrequency: string;
  employeeContributionPercent: number;
  employerContributionPercent: number;
  overtimeMultiplier: number;
  taxBrackets: { minAmount: number; maxAmount?: number | null; ratePercent: number }[];
}

interface ExchangeRate {
  id: number;
  fromCurrency: string;
  toCurrency: string;
  rate: number;
  effectiveDate: string;
  source: string;
}

export function PayrollPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canViewAll = hasPermission('payroll.view');
  const canManage = hasPermission('payroll.manage');
  const canApprove = hasPermission('payroll.approve');

  const [tab, setTab] = useState<PayrollTab>(canViewAll ? 'runs' : 'payslips');
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const [now] = useState(() => new Date());
  const [genYear, setGenYear] = useState(now.getFullYear());
  const [genMonth, setGenMonth] = useState(now.getMonth() + 1);
  const [genFreq, setGenFreq] = useState('Monthly');
  const [newRate, setNewRate] = useState({
    fromCurrency: 'EUR',
    toCurrency: 'USD',
    rate: 1.09,
    effectiveDate: now.toISOString().slice(0, 10),
    source: 'Manual',
  });

  const payslipsQuery = useQuery({
    queryKey: queryKeys.payroll.myPayslips,
    queryFn: ({ signal }) => api.get<PayrollItem[]>('/api/payroll/my-payslips', { signal }),
    enabled: tab === 'payslips',
    staleTime: STALE_TIMES.DEFAULT,
  });

  const runsQuery = useQuery({
    queryKey: queryKeys.payroll.runs,
    queryFn: ({ signal }) => api.get<PayrollRun[]>('/api/payroll/runs', { signal }),
    enabled: canViewAll && tab === 'runs',
    staleTime: STALE_TIMES.MEDIUM,
  });

  const rulesQuery = useQuery({
    queryKey: queryKeys.payroll.rules,
    queryFn: ({ signal }) => api.get<PayrollRule[]>('/api/payroll/rules', { signal }),
    enabled: canViewAll && tab === 'rules',
    staleTime: STALE_TIMES.STATIC,
  });

  const ratesQuery = useQuery({
    queryKey: queryKeys.payroll.exchangeRates,
    queryFn: ({ signal }) => api.get<ExchangeRate[]>('/api/payroll/exchange-rates', { signal }),
    enabled: canViewAll && tab === 'rates',
    staleTime: STALE_TIMES.DEFAULT,
  });

  const myPayslips = payslipsQuery.data ?? [];
  const runs = runsQuery.data ?? [];
  const rules = rulesQuery.data ?? [];
  const rates = ratesQuery.data ?? [];

  const handleGenerate = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const run = await api.post<PayrollRun>('/api/payroll/runs', {
        year: genYear,
        month: genMonth,
        payFrequency: genFreq,
        submitForApproval: true,
      });
      queryClient.setQueryData<PayrollRun[]>(queryKeys.payroll.runs, (prev) => [
        run,
        ...(prev ?? []),
      ]);
      setNotice(`Generated payroll run ${run.periodCode} (${run.itemCount} employees).`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to generate payroll run.');
    }
  };

  const handleReviewRun = async (id: number, status: 'Approved' | 'Rejected' | 'Paid') => {
    setError(null);
    setNotice(null);
    try {
      const updated = await api.patch<PayrollRun>(`/api/payroll/runs/${id}/review`, { status });
      queryClient.setQueryData<PayrollRun[]>(queryKeys.payroll.runs, (prev) =>
        (prev ?? []).map((r) => (r.id === id ? updated : r)),
      );
      setNotice(`Payroll run #${id} marked as ${status}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to review payroll run.');
    }
  };

  const handleAddRate = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await api.post<ExchangeRate>('/api/payroll/exchange-rates', newRate);
      queryClient.setQueryData<ExchangeRate[]>(queryKeys.payroll.exchangeRates, (prev) => [
        created,
        ...(prev ?? []),
      ]);
      setNotice(`Added FX rate ${created.fromCurrency} → ${created.toCurrency}: ${created.rate}`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to add exchange rate.');
    }
  };

  const openPayslip = async (itemId: number) => {
    const token = getStoredToken();
    const res = await fetch(`${env.apiBaseUrl}/api/payroll/items/${itemId}/payslip`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    });
    if (!res.ok) {
      setError('Unable to open payslip.');
      return;
    }
    const html = await res.text();
    const win = window.open('', '_blank');
    if (win) {
      win.document.write(html);
      win.document.close();
    }
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'International Payroll' }]} />

      <div className="tab-group" role="tablist" aria-label="Payroll sections">
        {canViewAll && (
          <button
            type="button"
            role="tab"
            aria-selected={tab === 'runs'}
            className={`tab-btn ${tab === 'runs' ? 'tab-btn--active' : ''}`}
            onClick={() => setTab('runs')}
          >
            <DollarSign size={14} aria-hidden="true" />
            <span>Payroll Runs ({runs.length})</span>
          </button>
        )}
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'payslips'}
          className={`tab-btn ${tab === 'payslips' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('payslips')}
        >
          <FileText size={14} aria-hidden="true" />
          <span>My Payslips ({myPayslips.length})</span>
        </button>
        {canViewAll && (
          <>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'rules'}
              className={`tab-btn ${tab === 'rules' ? 'tab-btn--active' : ''}`}
              onClick={() => setTab('rules')}
            >
              <Globe size={14} aria-hidden="true" />
              <span>Country Rules ({rules.length})</span>
            </button>
            <button
              type="button"
              role="tab"
              aria-selected={tab === 'rates'}
              className={`tab-btn ${tab === 'rates' ? 'tab-btn--active' : ''}`}
              onClick={() => setTab('rates')}
            >
              Exchange Rates ({rates.length})
            </button>
          </>
        )}
      </div>

      {notice && <div className="notice-banner" role="status">{notice}</div>}
      {error && <div className="state-box state-box--error" role="alert">{error}</div>}

      {tab === 'runs' && canViewAll && (
        <div className="stack-lg">
          {canManage && (
            <section className="card stack-md">
              <h2>Generate Payroll Run</h2>
              <form className="form-grid" onSubmit={handleGenerate}>
                <label>
                  <span>Year</span>
                  <input type="number" min={2020} max={2100} value={genYear} onChange={(e) => setGenYear(Number(e.target.value))} />
                </label>
                <label>
                  <span>Month</span>
                  <input type="number" min={1} max={12} value={genMonth} onChange={(e) => setGenMonth(Number(e.target.value))} />
                </label>
                <label>
                  <span>Pay Frequency</span>
                  <Select
                    value={genFreq}
                    onChange={setGenFreq}
                    ariaLabel="Pay frequency"
                    options={[
                      { value: 'Monthly', label: 'Monthly' },
                      { value: 'Biweekly', label: 'Biweekly' },
                      { value: 'Weekly', label: 'Weekly' },
                    ]}
                  />
                </label>
                <div className="form-actions">
                  <Button type="submit">
                    <Play size={14} />
                    <span>Run Payroll</span>
                  </Button>
                </div>
              </form>
            </section>
          )}

          <section className="card">
            <div className="card-header">
              <h2>Payroll Runs</h2>
            </div>
            {runs.length === 0 ? (
              <EmptyState title="No payroll runs yet" description="Generate your first international payroll run above." />
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Period</th>
                      <th>Frequency</th>
                      <th>Employees</th>
                      <th>Gross</th>
                      <th>Tax</th>
                      <th>Net</th>
                      <th>Status</th>
                      {canApprove && <th className="text-right">Action</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {runs.map((r) => (
                      <tr key={r.id}>
                        <td><strong>{r.periodCode}</strong></td>
                        <td>{r.payFrequency}</td>
                        <td>{r.itemCount}</td>
                        <td>{r.baseCurrency} {r.totalGrossBaseCurrency.toLocaleString()}</td>
                        <td>{r.baseCurrency} {r.totalTaxBaseCurrency.toLocaleString()}</td>
                        <td><strong>{r.baseCurrency} {r.totalNetBaseCurrency.toLocaleString()}</strong></td>
                        <td><StatusBadge status={r.status} /></td>
                        {canApprove && (
                          <td className="text-right">
                            {(r.status === 'Draft' || r.status === 'PendingApproval') ? (
                              <div style={{ display: 'inline-flex', gap: 6 }}>
                                <Button size="sm" onClick={() => void handleReviewRun(r.id, 'Approved')}>
                                  <CheckCircle2 size={14} />
                                  <span>Finalize</span>
                                </Button>
                                <Button size="sm" variant="secondary" onClick={() => void handleReviewRun(r.id, 'Rejected')}>
                                  Reject
                                </Button>
                              </div>
                            ) : (
                              <span className="muted-text">Immutable</span>
                            )}
                          </td>
                        )}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
        </div>
      )}

      {tab === 'payslips' && (
        <section className="card">
          <div className="card-header">
            <h2>My Payslips</h2>
          </div>
          {myPayslips.length === 0 ? (
            <EmptyState title="No payslips available" description="Your generated payslips will appear here after payroll runs." />
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Currency</th>
                    <th>Gross</th>
                    <th>Tax</th>
                    <th>Statutory</th>
                    <th>Net</th>
                    <th>Status</th>
                    <th className="text-right">Payslip</th>
                  </tr>
                </thead>
                <tbody>
                  {myPayslips.map((p) => (
                    <tr key={p.id}>
                      <td><code>{p.currency}</code></td>
                      <td>{p.grossSalary.toLocaleString()}</td>
                      <td>{p.taxAmount.toLocaleString()}</td>
                      <td>{p.statutoryContribution.toLocaleString()}</td>
                      <td><strong>{p.netSalary.toLocaleString()}</strong></td>
                      <td><StatusBadge status={p.isFinalized ? 'Approved' : 'Pending'} /></td>
                      <td className="text-right">
                        <Button size="sm" variant="secondary" onClick={() => void openPayslip(p.id)}>
                          Print / PDF
                        </Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {tab === 'rules' && canViewAll && (
        <section className="card">
          <div className="card-header">
            <h2>Country Payroll Rules (Versioned)</h2>
          </div>
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Country</th>
                  <th>Currency</th>
                  <th>Effective Date</th>
                  <th>Employee Contrib</th>
                  <th>Employer Contrib</th>
                  <th>OT Multiplier</th>
                  <th>Brackets</th>
                </tr>
              </thead>
              <tbody>
                {rules.map((r) => (
                  <tr key={r.id}>
                    <td className="row-title">{r.country}</td>
                    <td><code>{r.currency}</code></td>
                    <td>{r.effectiveDate}</td>
                    <td>{r.employeeContributionPercent}%</td>
                    <td>{r.employerContributionPercent}%</td>
                    <td>{r.overtimeMultiplier}×</td>
                    <td className="muted-text">{r.taxBrackets.length} slabs</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </section>
      )}

      {tab === 'rates' && canViewAll && (
        <div className="stack-lg">
          {canManage && (
            <section className="card stack-md">
              <h2>Add Exchange Rate</h2>
              <form className="form-grid" onSubmit={handleAddRate}>
                <label>
                  <span>From</span>
                  <input required value={newRate.fromCurrency} onChange={(e) => setNewRate({ ...newRate, fromCurrency: e.target.value })} />
                </label>
                <label>
                  <span>To</span>
                  <input required value={newRate.toCurrency} onChange={(e) => setNewRate({ ...newRate, toCurrency: e.target.value })} />
                </label>
                <label>
                  <span>Rate</span>
                  <input type="number" step="0.0001" required value={newRate.rate} onChange={(e) => setNewRate({ ...newRate, rate: Number(e.target.value) })} />
                </label>
                <label>
                  <span>Source</span>
                  <input required value={newRate.source} onChange={(e) => setNewRate({ ...newRate, source: e.target.value })} />
                </label>
                <div className="form-actions">
                  <Button type="submit">Save Rate</Button>
                </div>
              </form>
            </section>
          )}
          <section className="card">
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Pair</th>
                    <th>Rate</th>
                    <th>Effective Date</th>
                    <th>Source</th>
                  </tr>
                </thead>
                <tbody>
                  {rates.map((rt) => (
                    <tr key={rt.id}>
                      <td><code>{rt.fromCurrency} → {rt.toCurrency}</code></td>
                      <td><strong>{rt.rate}</strong></td>
                      <td>{rt.effectiveDate}</td>
                      <td className="muted-text">{rt.source}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}
    </div>
  );
}

