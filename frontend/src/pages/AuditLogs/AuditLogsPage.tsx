import { ShieldAlert } from 'lucide-react';
import { useEffect, useState } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { EmptyState } from '../../components/common/EmptyState';
import { Pagination } from '../../components/common/Pagination';
import { Select } from '../../components/common/Select';
import { adminService } from '../../features/admin/services/adminService';
import type { PagedAuditLogsResult } from '../../features/admin/types';

const MODULE_OPTIONS = [
  { value: '', label: 'All Modules' },
  { value: 'Auth', label: 'Auth' },
  { value: 'RBAC', label: 'RBAC' },
  { value: 'Settings', label: 'Settings' },
  { value: 'Employees', label: 'Employees' },
  { value: 'Departments', label: 'Departments' },
  { value: 'Attendance', label: 'Attendance' },
  { value: 'Leaves', label: 'Leaves' },
];

export function AuditLogsPage() {
  const [moduleFilter, setModuleFilter] = useState('');
  const [page, setPage] = useState(1);
  const [data, setData] = useState<PagedAuditLogsResult | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    adminService
      .getAuditLogs({
        module: moduleFilter || undefined,
        page,
        pageSize: 20,
      })
      .then((result) => {
        if (!active) return;
        setData(result);
        setError(null);
      })
      .catch((err) => {
        if (!active) return;
        setError(err instanceof Error ? err.message : 'Unable to load audit logs.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [moduleFilter, page]);

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Audit Logs' }]} />

      <section className="card stack-md">
        <div className="card-header">
          <div>
            <h2>Security & Compliance Audit Trail</h2>
            <span className="muted-text">Immutable record of administrative and auth events</span>
          </div>
          <div style={{ minWidth: 180 }}>
            <Select
              value={moduleFilter}
              options={MODULE_OPTIONS}
              onChange={(val) => {
                setModuleFilter(val);
                setPage(1);
              }}
            />
          </div>
        </div>

        {error && <div className="state-box state-box--error">{error}</div>}

        {loading ? (
          <div className="state-box">Loading audit logs...</div>
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            icon={<ShieldAlert size={28} />}
            title="No audit events found"
            description="Administrative, authentication, and permission changes will appear here automatically."
          />
        ) : (
          <>
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Timestamp (UTC)</th>
                    <th>Actor</th>
                    <th>Module</th>
                    <th>Action</th>
                    <th>Entity</th>
                    <th>IP</th>
                    <th>Notes</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((log) => (
                    <tr key={log.id}>
                      <td className="muted-text" style={{ whiteSpace: 'nowrap' }}>
                        {new Date(log.timestampUtc).toLocaleString()}
                      </td>
                      <td>
                        <div className="row-title">{log.actorEmail}</div>
                        <div className="muted-text">{log.actorRole}</div>
                      </td>
                      <td><code>{log.module}</code></td>
                      <td><code>{log.action}</code></td>
                      <td className="muted-text">
                        {log.entityType}
                        {log.entityId ? ` #${log.entityId}` : ''}
                      </td>
                      <td className="muted-text">{log.ipAddress ?? '—'}</td>
                      <td className="muted-text">{log.notes ?? '—'}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>

            <Pagination
              page={data.page}
              totalPages={data.totalPages}
              totalCount={data.totalCount}
              pageSize={data.pageSize}
              onPageChange={setPage}
            />
          </>
        )}
      </section>
    </div>
  );
}
