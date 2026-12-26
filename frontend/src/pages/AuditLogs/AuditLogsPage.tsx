import { keepPreviousData, useQuery } from '@tanstack/react-query';
import { ShieldAlert } from 'lucide-react';
import { useState } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { EmptyState } from '../../components/common/EmptyState';
import { ErrorState } from '../../components/common/ErrorState';
import { TableLoader } from '../../components/common/Loading';
import { Pagination } from '../../components/common/Pagination';
import { Select } from '../../components/common/Select';
import { SkeletonTable } from '../../components/common/Skeleton';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { adminService } from '../../features/admin/services/adminService';

const PAGE_SIZE = 20;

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

  const query = useQuery({
    queryKey: queryKeys.auditLogs.list({
      module: moduleFilter || undefined,
      page,
      pageSize: PAGE_SIZE,
    }),
    queryFn: ({ signal }) =>
      adminService.getAuditLogs(
        {
          module: moduleFilter || undefined,
          page,
          pageSize: PAGE_SIZE,
        },
        signal,
      ),
    staleTime: STALE_TIMES.MEDIUM,
    placeholderData: keepPreviousData,
  });

  const data = query.data ?? null;
  const error = query.error instanceof Error ? query.error.message : null;

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Audit Logs' }]} />

      <section className="card stack-md">
        <div className="card-header">
          <div>
            <h2>Security &amp; Compliance Audit Trail</h2>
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

        {error && (
          <ErrorState
            title="Unable to load audit logs"
            message={error}
            onRetry={() => void query.refetch()}
          />
        )}

        {query.isPending ? (
          <SkeletonTable rows={8} columns={7} label="Loading audit logs" />
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            icon={<ShieldAlert size={24} />}
            title="No audit events found"
            description="Administrative, authentication, and permission changes will appear here automatically."
          />
        ) : (
          <TableLoader loading={query.isFetching} label="Refreshing audit logs...">
            <div className="table-wrap table-wrap--scrollable">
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
          </TableLoader>
        )}
      </section>
    </div>
  );
}
