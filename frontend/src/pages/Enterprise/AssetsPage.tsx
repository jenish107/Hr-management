import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Laptop, RotateCcw, Search, UserPlus } from 'lucide-react';
import { useMemo, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { Modal } from '../../components/common/Modal';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import { useDebounce } from '../../hooks/useDebounce';
import { useModal } from '../../hooks/useModal';
import { employeeService } from '../../services/employeeService';
import { enterpriseService, type AssetItem } from '../../services/enterpriseService';

const CATEGORY_OPTIONS = [
  { value: 'Laptop', label: 'Laptop' },
  { value: 'Monitor', label: 'Monitor' },
  { value: 'Phone', label: 'Phone' },
  { value: 'Accessory', label: 'Accessory' },
  { value: 'Other', label: 'Other' },
];

const STATUS_FILTER_OPTIONS = [
  { value: 'All', label: 'All Statuses' },
  { value: 'Available', label: 'Available' },
  { value: 'Assigned', label: 'Assigned' },
];

export function AssetsPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canManage = hasPermission('asset.manage');

  const [name, setName] = useState('');
  const [serial, setSerial] = useState('');
  const [category, setCategory] = useState('Laptop');
  const [purchasePrice, setPurchasePrice] = useState('1200');
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('All');
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const debouncedSearch = useDebounce(search, 250);
  const assignModal = useModal();
  const [selectedAsset, setSelectedAsset] = useState<AssetItem | null>(null);
  const [assignEmployeeId, setAssignEmployeeId] = useState('');
  const [assignNotes, setAssignNotes] = useState('');

  const assetsQuery = useQuery({
    queryKey: queryKeys.assets,
    queryFn: ({ signal }) => enterpriseService.getAssets(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const employeesQuery = useQuery({
    queryKey: queryKeys.employees.list({ page: 1, pageSize: 200 }),
    queryFn: ({ signal }) => employeeService.getAll({ page: 1, pageSize: 200 }, signal),
    enabled: canManage && assignModal.isOpen,
    staleTime: STALE_TIMES.DEFAULT,
  });

  const assets = useMemo(() => assetsQuery.data ?? [], [assetsQuery.data]);

  const filteredAssets = useMemo(() => {
    const q = debouncedSearch.trim().toLowerCase();
    return assets.filter((a) => {
      if (statusFilter !== 'All' && a.status !== statusFilter) return false;
      if (!q) return true;
      return (
        a.name.toLowerCase().includes(q) ||
        a.serialNumber.toLowerCase().includes(q) ||
        a.category.toLowerCase().includes(q) ||
        (a.assignedToName ?? '').toLowerCase().includes(q)
      );
    });
  }, [assets, debouncedSearch, statusFilter]);

  const employeeOptions = useMemo(
    () =>
      (employeesQuery.data?.items ?? []).map((emp) => ({
        value: String(emp.id),
        label: emp.fullName,
        hint: emp.departmentName,
      })),
    [employeesQuery.data],
  );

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
      setCategory('Laptop');
      setPurchasePrice('1200');
      setSuccess(`Registered asset "${created.name}".`);
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to register asset.');
    },
  });

  const assignMutation = useMutation({
    mutationFn: (payload: { id: number; employeeId: number; employeeName: string; notes: string }) =>
      enterpriseService.assignAsset(payload.id, payload.employeeId, payload.employeeName, payload.notes),
    onSuccess: (updated) => {
      queryClient.setQueryData<AssetItem[]>(queryKeys.assets, (prev) =>
        (prev ?? []).map((item) => (item.id === updated.id ? updated : item)),
      );
      setSuccess(`Assigned "${updated.name}" to ${updated.assignedToName ?? 'employee'}.`);
      setSelectedAsset(null);
      setAssignEmployeeId('');
      setAssignNotes('');
      assignModal.close();
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to assign asset.');
    },
  });

  const returnMutation = useMutation({
    mutationFn: (id: number) => enterpriseService.returnAsset(id),
    onSuccess: (updated) => {
      queryClient.setQueryData<AssetItem[]>(queryKeys.assets, (prev) =>
        (prev ?? []).map((item) => (item.id === updated.id ? updated : item)),
      );
      setSuccess(`Marked "${updated.name}" as returned and available.`);
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Unable to return asset.');
    },
  });

  const handleAdd = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setSuccess(null);
    const parsedPrice = Number(purchasePrice);
    createMutation.mutate({
      name: name.trim(),
      serialNumber: serial.trim(),
      category,
      purchasePrice: Number.isFinite(parsedPrice) && parsedPrice >= 0 ? parsedPrice : 0,
      status: 'Available',
    });
  };

  const openAssignModal = (asset: AssetItem) => {
    setError(null);
    setSuccess(null);
    setSelectedAsset(asset);
    setAssignEmployeeId('');
    setAssignNotes('');
    assignModal.open();
  };

  const handleAssignSubmit = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!selectedAsset || !assignEmployeeId) return;
    const emp = (employeesQuery.data?.items ?? []).find(
      (item) => String(item.id) === assignEmployeeId,
    );
    if (!emp) return;
    setError(null);
    setSuccess(null);
    assignMutation.mutate({
      id: selectedAsset.id,
      employeeId: emp.id,
      employeeName: emp.fullName,
      notes: assignNotes.trim(),
    });
  };

  const handleReturn = (asset: AssetItem) => {
    setError(null);
    setSuccess(null);
    returnMutation.mutate(asset.id);
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Asset Management' }]} />
      {error && <div className="state-box state-box--error" role="alert">{error}</div>}
      {success && <div className="state-box" role="status">{success}</div>}

      {canManage && (
        <section className="card stack-md">
          <h2>Register Asset</h2>
          <form className="form-grid" onSubmit={handleAdd}>
            <label>
              <span>Asset Name *</span>
              <input
                required
                value={name}
                onChange={(e) => setName(e.target.value)}
                placeholder="MacBook Pro 16"
              />
            </label>
            <label>
              <span>Serial Number *</span>
              <input
                required
                value={serial}
                onChange={(e) => setSerial(e.target.value)}
                placeholder="SN-001"
              />
            </label>
            <label>
              <span>Category</span>
              <Select
                value={category}
                options={CATEGORY_OPTIONS}
                onChange={setCategory}
                ariaLabel="Asset category"
              />
            </label>
            <label>
              <span>Purchase Price</span>
              <input
                type="number"
                min="0"
                step="0.01"
                value={purchasePrice}
                onChange={(e) => setPurchasePrice(e.target.value)}
                placeholder="1200"
              />
            </label>
            <div className="form-actions">
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'Registering...' : 'Register Asset'}
              </Button>
            </div>
          </form>
        </section>
      )}

      <section className="card stack-md">
        <div className="card-header">
          <h2>
            {canManage ? 'Company Assets' : 'My Assigned Assets'} ({filteredAssets.length})
          </h2>
          <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap', alignItems: 'center' }}>
            <div style={{ position: 'relative', display: 'flex', alignItems: 'center' }}>
              <Search
                size={15}
                aria-hidden="true"
                style={{ position: 'absolute', left: '0.65rem', opacity: 0.6 }}
              />
              <input
                type="search"
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                placeholder="Search serial, name, assignee..."
                aria-label="Search assets"
                style={{ paddingLeft: '2rem', minWidth: '220px' }}
              />
            </div>
            <div style={{ minWidth: '150px' }}>
              <Select
                value={statusFilter}
                options={STATUS_FILTER_OPTIONS}
                onChange={setStatusFilter}
                ariaLabel="Filter assets by status"
              />
            </div>
          </div>
        </div>

        {assetsQuery.isLoading ? (
          <div className="state-box">Loading assets...</div>
        ) : assetsQuery.isError ? (
          <div className="state-box state-box--error stack-md">
            <p>
              {assetsQuery.error instanceof Error
                ? assetsQuery.error.message
                : 'Failed to load assets.'}
            </p>
            <Button variant="secondary" onClick={() => void assetsQuery.refetch()}>
              Retry
            </Button>
          </div>
        ) : filteredAssets.length === 0 ? (
          <EmptyState
            icon={<Laptop size={26} />}
            title={assets.length === 0 ? 'No assets registered' : 'No matching assets'}
            description={
              assets.length === 0
                ? canManage
                  ? 'Track laptops, devices, warranties, and employee assignments.'
                  : 'You currently have no company assets assigned.'
                : 'Try adjusting your search or status filter.'
            }
          />
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Serial</th>
                  <th>Name</th>
                  <th>Category</th>
                  <th>Assigned To</th>
                  <th>Status</th>
                  {canManage && <th>Actions</th>}
                </tr>
              </thead>
              <tbody>
                {filteredAssets.map((a) => (
                  <tr key={a.id}>
                    <td>
                      <code>{a.serialNumber}</code>
                    </td>
                    <td className="row-title">{a.name}</td>
                    <td>{a.category}</td>
                    <td>{a.assignedToName ?? '—'}</td>
                    <td>
                      <StatusBadge status={a.status === 'Available' ? 'Active' : 'Pending'} />
                    </td>
                    {canManage && (
                      <td>
                        {a.status === 'Available' ? (
                          <Button
                            variant="secondary"
                            size="sm"
                            onClick={() => openAssignModal(a)}
                          >
                            <UserPlus size={14} aria-hidden="true" />
                            <span>Assign</span>
                          </Button>
                        ) : (
                          <Button
                            variant="secondary"
                            size="sm"
                            disabled={returnMutation.isPending}
                            onClick={() => handleReturn(a)}
                          >
                            <RotateCcw size={14} aria-hidden="true" />
                            <span>Return</span>
                          </Button>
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

      {assignModal.isOpen && selectedAsset && (
        <Modal
          title={`Assign ${selectedAsset.name}`}
          isClosing={assignModal.isClosing}
          onClose={assignModal.close}
        >
          <form className="stack-md" onSubmit={handleAssignSubmit}>
            <p className="muted-text">
              Serial: <code>{selectedAsset.serialNumber}</code>
            </p>
            <label>
              <span>Employee *</span>
              <Select
                value={assignEmployeeId}
                options={employeeOptions}
                onChange={setAssignEmployeeId}
                placeholder={
                  employeesQuery.isLoading ? 'Loading employees...' : 'Select an employee'
                }
                ariaLabel="Select employee to assign asset"
                disabled={employeesQuery.isLoading}
              />
            </label>
            <label>
              <span>Notes</span>
              <input
                value={assignNotes}
                onChange={(e) => setAssignNotes(e.target.value)}
                placeholder="Optional handover condition or notes"
              />
            </label>
            <div className="form-actions">
              <Button variant="secondary" type="button" onClick={assignModal.close}>
                Cancel
              </Button>
              <Button
                type="submit"
                disabled={!assignEmployeeId || assignMutation.isPending}
              >
                {assignMutation.isPending ? 'Assigning...' : 'Confirm Assignment'}
              </Button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
