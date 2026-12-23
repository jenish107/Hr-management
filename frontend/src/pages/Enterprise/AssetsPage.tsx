import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Laptop } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { enterpriseService, type AssetItem } from '../../services/enterpriseService';

export function AssetsPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('asset.manage');
  const [name, setName] = useState('');
  const [serial, setSerial] = useState('');
  const [error, setError] = useState<string | null>(null);

  const assetsQuery = useQuery({
    queryKey: queryKeys.assets,
    queryFn: ({ signal }) => enterpriseService.getAssets(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const assets = assetsQuery.data ?? [];

  const createMutation = useMutation({
    mutationFn: (payload: {
      name: string;
      serialNumber: string;
      category: string;
      purchasePrice: number;
      status: string;
    }) => enterpriseService.createAsset(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<AssetItem[]>(queryKeys.assets, (prev) => [created, ...(prev ?? [])]);
      setName('');
      setSerial('');
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to register asset.');
    },
  });

  const handleAdd = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    createMutation.mutate({
      name: name.trim(),
      serialNumber: serial.trim(),
      category: 'Laptop',
      purchasePrice: 1200,
      status: 'Available',
    });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Asset Management' }]} />
      {error && <div className="state-box state-box--error">{error}</div>}
      {canManage && (
        <section className="card stack-md">
          <h2>Register Asset</h2>
          <form className="form-grid" onSubmit={handleAdd}>
            <label><span>Asset Name *</span><input required value={name} onChange={(e) => setName(e.target.value)} placeholder="MacBook Pro 16" /></label>
            <label><span>Serial Number *</span><input required value={serial} onChange={(e) => setSerial(e.target.value)} placeholder="SN-001" /></label>
            <div className="form-actions"><Button type="submit" disabled={createMutation.isPending}>Register Asset</Button></div>
          </form>
        </section>
      )}
      <section className="card">
        <div className="card-header"><h2>Company Assets ({assets.length})</h2></div>
        {assets.length === 0 ? (
          <EmptyState icon={<Laptop size={26} />} title="No assets registered" description="Track laptops, devices, warranties, and employee assignments." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Serial</th><th>Name</th><th>Category</th><th>Assigned To</th><th>Status</th></tr></thead><tbody>
            {assets.map((a) => (<tr key={a.id}><td><code>{a.serialNumber}</code></td><td className="row-title">{a.name}</td><td>{a.category}</td><td>{a.assignedToName ?? '—'}</td><td><StatusBadge status={a.status === 'Available' ? 'Active' : 'Pending'} /></td></tr>))}
          </tbody></table></div>
        )}
      </section>
    </div>
  );
}
