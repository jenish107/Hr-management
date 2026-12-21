import { Laptop } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { StatusBadge } from '../../components/common/StatusBadge';
import { useAuth } from '../../hooks/useAuth';
import { api } from '../../services/api';

interface Asset { id: number; name: string; category: string; serialNumber: string; purchasePrice: number; status: string; assignedToName?: string | null; }

export function AssetsPage() {
  const { hasPermission } = useAuth();
  const canManage = hasPermission('asset.manage');
  const [assets, setAssets] = useState<Asset[]>([]);
  const [name, setName] = useState('');
  const [serial, setSerial] = useState('');
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    api.get<Asset[]>('/api/assets').then((a) => { if (active) setAssets(a); }).catch(() => {});
    return () => { active = false; };
  }, []);

  const handleAdd = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await api.post<Asset>('/api/assets', {
        name: name.trim(), serialNumber: serial.trim(), category: 'Laptop', purchasePrice: 1200, status: 'Available',
      });
      setAssets((prev) => [created, ...prev]);
      setName('');
      setSerial('');
    } catch (err) { setError(err instanceof Error ? err.message : 'Unable to register asset.'); }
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
            <div className="form-actions"><Button type="submit">Register Asset</Button></div>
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

