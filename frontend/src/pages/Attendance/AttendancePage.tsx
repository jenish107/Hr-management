import { useQuery, useQueryClient } from '@tanstack/react-query';
import {
  CheckCircle2,
  Clock,
  Coffee,
  Download,
  MapPin,
  Plus,
  Trash2,
} from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { EmptyState } from '../../components/common/EmptyState';
import { Select } from '../../components/common/Select';
import { StatusBadge } from '../../components/common/StatusBadge';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { AttendanceModal } from '../../features/attendance/components/AttendanceModal';
import { attendanceService } from '../../features/attendance/services/attendanceService';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import type {
  AttendanceCorrection,
  AttendanceMethod,
  AttendanceStatus,
  OfficeLocation,
  ShiftDefinition,
} from '../../types/attendance.types';
import { ATTENDANCE_STATUS_OPTIONS } from '../../utils/constants';
import { getTodayIsoDate } from '../../utils/formatDate';

type AttendanceTab = 'my' | 'logs' | 'shifts' | 'offices' | 'corrections';

const METHOD_OPTIONS: { value: AttendanceMethod; label: string }[] = [
  { value: 'Web', label: 'Web Check-In' },
  { value: 'GPS', label: 'GPS Geofence Check-In' },
  { value: 'Remote', label: 'Remote Work' },
];

function formatMinutes(min?: number): string {
  if (!min || min <= 0) return '0m';
  const h = Math.floor(min / 60);
  const m = min % 60;
  return h > 0 ? `${h}h ${m}m` : `${m}m`;
}

export function AttendancePage() {
  const { user, hasPermission } = useAuth();
  const canManage = hasPermission('attendance.manage');
  const canApprove = hasPermission('attendance.approve');
  const { attendance, employees, dashboard } = useHrApp();
  const queryClient = useQueryClient();
  const modal = useModal();

  const [tab, setTab] = useState<AttendanceTab>('my');
  const [method, setMethod] = useState<AttendanceMethod>('Web');
  const [selectedOfficeId, setSelectedOfficeId] = useState<string>('');
  const [busy, setBusy] = useState(false);
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [exporting, setExporting] = useState(false);

  const officesQuery = useQuery({
    queryKey: queryKeys.attendance.offices,
    queryFn: ({ signal }) => attendanceService.getOffices(signal),
    staleTime: STALE_TIMES.STATIC,
  });

  const shiftsQuery = useQuery({
    queryKey: queryKeys.attendance.shifts,
    queryFn: ({ signal }) => attendanceService.getShifts(signal),
    enabled: tab === 'shifts' || tab === 'my',
    staleTime: STALE_TIMES.STATIC,
  });

  const correctionsQuery = useQuery({
    queryKey: queryKeys.attendance.corrections,
    queryFn: ({ signal }) => attendanceService.getCorrections(signal),
    enabled: tab === 'corrections',
    staleTime: STALE_TIMES.MEDIUM,
  });

  const offices = officesQuery.data ?? [];
  const shifts = shiftsQuery.data ?? [];
  const corrections = correctionsQuery.data ?? [];
  const effectiveOfficeId = selectedOfficeId || (offices[0] ? String(offices[0].id) : '');

  const [corrDate, setCorrDate] = useState(getTodayIsoDate());
  const [corrIn, setCorrIn] = useState('09:00');
  const [corrOut, setCorrOut] = useState('17:30');
  const [corrStatus, setCorrStatus] = useState<AttendanceStatus>('Present');
  const [corrReason, setCorrReason] = useState('');

  const [newShift, setNewShift] = useState({
    name: '',
    code: '',
    startTime: '09:00',
    endTime: '17:30',
    isOvernight: false,
    isFlexible: false,
    gracePeriodMinutes: 15,
    halfDayHoursThreshold: 4,
    fullDayHours: 8,
  });

  const [newOffice, setNewOffice] = useState({
    name: '',
    address: '',
    latitude: 37.7749,
    longitude: -122.4194,
    geofenceRadiusMeters: 150,
    maxAccuracyMeters: 100,
    allowWebAttendance: true,
    allowGpsAttendance: true,
    allowRemoteAttendance: true,
    isActive: true,
  });

  const todayIso = getTodayIsoDate();
  const myEmployee = employees.employees.find(
    (emp) => emp.id === user?.employeeId || emp.email.toLowerCase() === (user?.email.toLowerCase() ?? ''),
  );
  const myTodayRecord = myEmployee
    ? attendance.records.find((rec) => rec.employeeId === myEmployee.id && rec.date === todayIso)
    : undefined;
  const activeBreak = (myTodayRecord?.breaks ?? []).find((b) => !b.endUtc);

  const readGpsPayload = async () => {
    if (method !== 'GPS') {
      return { method, officeLocationId: effectiveOfficeId ? Number(effectiveOfficeId) : null };
    }
    if (!navigator.geolocation) {
      return { method, permissionDenied: true };
    }
    return new Promise<{
      method: AttendanceMethod;
      officeLocationId?: number | null;
      latitude?: number;
      longitude?: number;
      accuracyMeters?: number;
      permissionDenied?: boolean;
    }>((resolve) => {
      navigator.geolocation.getCurrentPosition(
        (pos) =>
          resolve({
            method,
            officeLocationId: effectiveOfficeId ? Number(effectiveOfficeId) : null,
            latitude: pos.coords.latitude,
            longitude: pos.coords.longitude,
            accuracyMeters: pos.coords.accuracy,
          }),
        () => resolve({ method, permissionDenied: true }),
        { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 },
      );
    });
  };

  const handleClockAction = async (kind: 'in' | 'out') => {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const payload = await readGpsPayload();
      const rec =
        kind === 'in'
          ? await attendanceService.checkIn(payload)
          : await attendanceService.checkOut(payload);
      await Promise.all([attendance.loadAttendance(), dashboard.refresh()]);
      setNotice(
        kind === 'in'
          ? `Checked in at ${rec.checkInTime} (${rec.method}).`
          : `Checked out at ${rec.checkOutTime}. Worked: ${formatMinutes(rec.workedMinutes)}.`,
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to record attendance.');
    } finally {
      setBusy(false);
    }
  };

  const handleBreakAction = async (kind: 'start' | 'end') => {
    setBusy(true);
    setError(null);
    setNotice(null);
    try {
      const rec =
        kind === 'start'
          ? await attendanceService.startBreak('Break')
          : await attendanceService.endBreak();
      await attendance.loadAttendance();
      setNotice(
        kind === 'start'
          ? 'Break started.'
          : `Break ended. Total break today: ${formatMinutes(rec.totalBreakMinutes)}.`,
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to update break.');
    } finally {
      setBusy(false);
    }
  };

  const handleExport = async () => {
    setExporting(true);
    try {
      await attendanceService.exportCsv(attendance.dateRange);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Export failed.');
    } finally {
      setExporting(false);
    }
  };

  const handleCreateCorrection = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const created = await attendanceService.createCorrection({
        date: corrDate,
        requestedCheckInTime: corrIn,
        requestedCheckOutTime: corrOut,
        requestedStatus: corrStatus,
        reason: corrReason.trim(),
      });
      queryClient.setQueryData<AttendanceCorrection[]>(
        queryKeys.attendance.corrections,
        (prev) => [
          {
            ...created,
            employeeName: myEmployee?.fullName ?? user?.fullName ?? 'Me',
            employeeCode: myEmployee?.employeeCode ?? '',
            departmentName: myEmployee?.departmentName ?? '',
          },
          ...(prev ?? []),
        ],
      );
      setCorrReason('');
      setNotice('Correction request submitted for approval.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to submit correction.');
    }
  };

  const handleReviewCorrection = async (id: number, status: 'Approved' | 'Rejected') => {
    setError(null);
    try {
      const updated = await attendanceService.reviewCorrection(id, { status });
      queryClient.setQueryData<AttendanceCorrection[]>(
        queryKeys.attendance.corrections,
        (prev) =>
          (prev ?? []).map((c) =>
            c.id === id ? { ...c, status: updated.status, reviewedByName: updated.reviewedByName } : c,
          ),
      );
      if (status === 'Approved') {
        await attendance.loadAttendance();
      }
      setNotice(`Correction request #${id} ${status.toLowerCase()}.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to review correction.');
    }
  };

  const handleCreateShift = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await attendanceService.createShift({
        ...newShift,
        name: newShift.name.trim(),
        code: newShift.code.trim().toUpperCase(),
        isDefault: false,
        isActive: true,
      });
      queryClient.setQueryData<ShiftDefinition[]>(queryKeys.attendance.shifts, (prev) => [
        ...(prev ?? []),
        created,
      ]);
      setNewShift({ ...newShift, name: '', code: '' });
      setNotice(`Shift "${created.name}" created.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to create shift.');
    }
  };

  const handleCreateOffice = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await attendanceService.createOffice({
        ...newOffice,
        name: newOffice.name.trim(),
        address: newOffice.address.trim(),
      });
      queryClient.setQueryData<OfficeLocation[]>(queryKeys.attendance.offices, (prev) => [
        ...(prev ?? []),
        created,
      ]);
      setNewOffice({ ...newOffice, name: '', address: '' });
      setNotice(`Office "${created.name}" added.`);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Unable to create office.');
    }
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Attendance' }]} />

      <div className="tab-group" role="tablist" aria-label="Attendance sections">
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'my'}
          className={`tab-btn ${tab === 'my' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('my')}
        >
          <Clock size={14} aria-hidden="true" />
          <span>My Attendance</span>
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'logs'}
          className={`tab-btn ${tab === 'logs' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('logs')}
        >
          Logs &amp; Reports
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'corrections'}
          className={`tab-btn ${tab === 'corrections' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('corrections')}
        >
          Corrections ({corrections.filter((c) => c.status === 'Pending').length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'shifts'}
          className={`tab-btn ${tab === 'shifts' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('shifts')}
        >
          Shifts ({shifts.length})
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'offices'}
          className={`tab-btn ${tab === 'offices' ? 'tab-btn--active' : ''}`}
          onClick={() => setTab('offices')}
        >
          <MapPin size={14} aria-hidden="true" />
          <span>Offices ({offices.length})</span>
        </button>
      </div>

      {notice && <div className="notice-banner" role="status">{notice}</div>}
      {error && <div className="state-box state-box--error" role="alert">{error}</div>}

      {tab === 'my' && (
        <section className="card stack-md">
          <div className="card-header">
            <h2>Today&apos;s Attendance ({todayIso})</h2>
            {myTodayRecord && <StatusBadge status={myTodayRecord.status} />}
          </div>

          <div className="form-grid">
            <label>
              <span>Attendance Method</span>
              <Select
                value={method}
                onChange={(val) => setMethod(val as AttendanceMethod)}
                ariaLabel="Attendance method"
                options={METHOD_OPTIONS}
              />
            </label>
            {method === 'GPS' && offices.length > 0 && (
              <label>
                <span>Office Location</span>
                <Select
                  value={effectiveOfficeId}
                  onChange={setSelectedOfficeId}
                  ariaLabel="Office location"
                  options={offices.map((o) => ({
                    value: String(o.id),
                    label: o.name,
                    hint: `${o.geofenceRadiusMeters}m`,
                  }))}
                />
              </label>
            )}
          </div>

          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10 }}>
            <Button disabled={busy || Boolean(myTodayRecord?.checkInTime)} onClick={() => void handleClockAction('in')}>
              <CheckCircle2 size={15} />
              <span>{busy ? 'Processing...' : 'Check In'}</span>
            </Button>
            <Button
              variant="secondary"
              disabled={busy || !myTodayRecord?.checkInTime || Boolean(myTodayRecord?.checkOutTime)}
              onClick={() => void handleClockAction('out')}
            >
              <Clock size={15} />
              <span>Check Out</span>
            </Button>
            {myTodayRecord?.checkInTime && !myTodayRecord?.checkOutTime && (
              <Button
                variant="secondary"
                disabled={busy}
                onClick={() => void handleBreakAction(activeBreak ? 'end' : 'start')}
              >
                <Coffee size={15} />
                <span>{activeBreak ? 'End Break' : 'Start Break'}</span>
              </Button>
            )}
          </div>

          {myTodayRecord && (
            <div className="two-col-grid" style={{ fontSize: 13 }}>
              <div>
                <strong>Check In:</strong> {myTodayRecord.checkInTime ?? '—'} · <strong>Check Out:</strong>{' '}
                {myTodayRecord.checkOutTime ?? '—'}
              </div>
              <div>
                <strong>Breaks:</strong> {formatMinutes(myTodayRecord.totalBreakMinutes)} ·{' '}
                <strong>Worked:</strong> {formatMinutes(myTodayRecord.workedMinutes)} ·{' '}
                <strong>Overtime:</strong> {formatMinutes(myTodayRecord.overtimeMinutes)}
              </div>
            </div>
          )}
        </section>
      )}

      {tab === 'logs' && (
        <div className="stack-lg">
          <div className="toolbar card">
            <div className="toolbar-filters">
              <div className="inline-filter">
                <span>Dates:</span>
                <DatePicker
                  mode="range"
                  className="filter-select"
                  value={attendance.dateRange}
                  onChange={attendance.setDateRange}
                  placeholder="All dates"
                  ariaLabel="Filter attendance by date range"
                  clearable
                />
              </div>
            </div>
            <div style={{ display: 'flex', gap: 8 }}>
              <Button variant="secondary" disabled={exporting} onClick={() => void handleExport()}>
                <Download size={15} />
                <span>{exporting ? 'Exporting...' : 'Export CSV'}</span>
              </Button>
              {canManage && (
                <Button disabled={employees.employees.length === 0} onClick={modal.open}>
                  <Plus size={16} />
                  <span>Mark Attendance</span>
                </Button>
              )}
            </div>
          </div>

          <section className="card">
            <div className="card-header">
              <h2>Attendance Log</h2>
              <span className="muted-text">{attendance.records.length} entries</span>
            </div>
            {attendance.records.length === 0 ? (
              <EmptyState title="No attendance logs" description="No records found for the selected date range." />
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Date</th>
                      <th>Employee</th>
                      <th>Method / Shift</th>
                      <th>In / Out</th>
                      <th>Breaks / Worked</th>
                      <th>GPS</th>
                      <th>Status</th>
                      {canManage && <th className="text-right">Action</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {attendance.records.map((rec) => (
                      <tr key={rec.id}>
                        <td>{rec.date}</td>
                        <td>
                          <div className="row-title">{rec.employeeName}</div>
                          <div className="muted-text">{rec.employeeCode} · {rec.departmentName}</div>
                        </td>
                        <td>
                          <div>{rec.method ?? 'Web'}</div>
                          <div className="muted-text">{rec.shiftName ?? '—'}</div>
                        </td>
                        <td>{rec.checkInTime ?? '—'} / {rec.checkOutTime ?? '—'}</td>
                        <td>
                          <div>{formatMinutes(rec.workedMinutes)}</div>
                          <div className="muted-text">Break: {formatMinutes(rec.totalBreakMinutes)}</div>
                        </td>
                        <td><code>{rec.checkInLocation?.verificationStatus ?? 'NotRequired'}</code></td>
                        <td><StatusBadge status={rec.status} /></td>
                        {canManage && (
                          <td className="text-right">
                            <button
                              type="button"
                              className="icon-btn icon-btn--danger"
                              title="Delete record"
                              onClick={() => void attendance.deleteAttendance(rec.id).then(() => dashboard.refresh())}
                            >
                              <Trash2 size={15} />
                            </button>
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

      {tab === 'corrections' && (
        <div className="stack-lg">
          <section className="card stack-md">
            <h2>Request Attendance Correction</h2>
            <form className="form-grid" onSubmit={handleCreateCorrection}>
              <label>
                <span>Date</span>
                <DatePicker value={corrDate} onChange={setCorrDate} ariaLabel="Correction date" />
              </label>
              <label>
                <span>Requested Status</span>
                <Select
                  value={corrStatus}
                  onChange={(val) => setCorrStatus(val as AttendanceStatus)}
                  ariaLabel="Requested status"
                  options={ATTENDANCE_STATUS_OPTIONS.map((s) => ({ value: s, label: s }))}
                />
              </label>
              <label>
                <span>Check-in (HH:mm)</span>
                <input value={corrIn} onChange={(e) => setCorrIn(e.target.value)} />
              </label>
              <label>
                <span>Check-out (HH:mm)</span>
                <input value={corrOut} onChange={(e) => setCorrOut(e.target.value)} />
              </label>
              <label className="form-full">
                <span>Reason *</span>
                <input required value={corrReason} onChange={(e) => setCorrReason(e.target.value)} placeholder="Explain why a correction is needed" />
              </label>
              <div className="form-actions">
                <Button type="submit">Submit Request</Button>
              </div>
            </form>
          </section>

          <section className="card">
            <div className="card-header">
              <h2>Correction Requests</h2>
            </div>
            {corrections.length === 0 ? (
              <EmptyState title="No correction requests" description="Submitted correction requests appear here." />
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Date</th>
                      <th>Requested</th>
                      <th>Reason</th>
                      <th>Status</th>
                      {canApprove && <th className="text-right">Review</th>}
                    </tr>
                  </thead>
                  <tbody>
                    {corrections.map((c) => (
                      <tr key={c.id}>
                        <td>{c.employeeName}</td>
                        <td>{c.date}</td>
                        <td>{c.requestedCheckInTime ?? '—'} – {c.requestedCheckOutTime ?? '—'}</td>
                        <td className="muted-text">{c.reason}</td>
                        <td><StatusBadge status={c.status} /></td>
                        {canApprove && (
                          <td className="text-right">
                            {c.status === 'Pending' ? (
                              <div style={{ display: 'inline-flex', gap: 6 }}>
                                <Button size="sm" onClick={() => void handleReviewCorrection(c.id, 'Approved')}>Approve</Button>
                                <Button size="sm" variant="secondary" onClick={() => void handleReviewCorrection(c.id, 'Rejected')}>Reject</Button>
                              </div>
                            ) : (
                              <span className="muted-text">{c.reviewedByName ?? 'Reviewed'}</span>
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

      {tab === 'shifts' && (
        <div className="stack-lg">
          {canManage && (
            <section className="card stack-md">
              <h2>Create Shift</h2>
              <form className="form-grid" onSubmit={handleCreateShift}>
                <label>
                  <span>Shift Name *</span>
                  <input required value={newShift.name} onChange={(e) => setNewShift({ ...newShift, name: e.target.value })} />
                </label>
                <label>
                  <span>Code *</span>
                  <input required value={newShift.code} onChange={(e) => setNewShift({ ...newShift, code: e.target.value })} />
                </label>
                <label>
                  <span>Start (HH:mm)</span>
                  <input required value={newShift.startTime} onChange={(e) => setNewShift({ ...newShift, startTime: e.target.value })} />
                </label>
                <label>
                  <span>End (HH:mm)</span>
                  <input required value={newShift.endTime} onChange={(e) => setNewShift({ ...newShift, endTime: e.target.value })} />
                </label>
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={newShift.isOvernight} onChange={(e) => setNewShift({ ...newShift, isOvernight: e.target.checked })} />
                  <span>Overnight shift</span>
                </label>
                <label style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <input type="checkbox" checked={newShift.isFlexible} onChange={(e) => setNewShift({ ...newShift, isFlexible: e.target.checked })} />
                  <span>Flexible shift</span>
                </label>
                <div className="form-actions">
                  <Button type="submit">Add Shift</Button>
                </div>
              </form>
            </section>
          )}
          <section className="card">
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Code</th>
                    <th>Name</th>
                    <th>Hours</th>
                    <th>Grace</th>
                    <th>Flags</th>
                  </tr>
                </thead>
                <tbody>
                  {shifts.map((s) => (
                    <tr key={s.id}>
                      <td><code>{s.code}</code></td>
                      <td>{s.name}</td>
                      <td>{s.startTime} – {s.endTime}</td>
                      <td>{s.gracePeriodMinutes}m</td>
                      <td className="muted-text">
                        {[s.isDefault ? 'Default' : '', s.isOvernight ? 'Overnight' : '', s.isFlexible ? 'Flexible' : '']
                          .filter(Boolean)
                          .join(', ') || 'Standard'}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {tab === 'offices' && (
        <div className="stack-lg">
          {canManage && (
            <section className="card stack-md">
              <h2>Add Office Location</h2>
              <form className="form-grid" onSubmit={handleCreateOffice}>
                <label>
                  <span>Office Name *</span>
                  <input required value={newOffice.name} onChange={(e) => setNewOffice({ ...newOffice, name: e.target.value })} />
                </label>
                <label>
                  <span>Address</span>
                  <input value={newOffice.address} onChange={(e) => setNewOffice({ ...newOffice, address: e.target.value })} />
                </label>
                <label>
                  <span>Latitude</span>
                  <input type="number" step="0.0001" value={newOffice.latitude} onChange={(e) => setNewOffice({ ...newOffice, latitude: Number(e.target.value) })} />
                </label>
                <label>
                  <span>Longitude</span>
                  <input type="number" step="0.0001" value={newOffice.longitude} onChange={(e) => setNewOffice({ ...newOffice, longitude: Number(e.target.value) })} />
                </label>
                <label>
                  <span>Geofence Radius (m)</span>
                  <input type="number" min={10} value={newOffice.geofenceRadiusMeters} onChange={(e) => setNewOffice({ ...newOffice, geofenceRadiusMeters: Number(e.target.value) })} />
                </label>
                <label>
                  <span>Max Accuracy (m)</span>
                  <input type="number" min={5} value={newOffice.maxAccuracyMeters} onChange={(e) => setNewOffice({ ...newOffice, maxAccuracyMeters: Number(e.target.value) })} />
                </label>
                <div className="form-actions">
                  <Button type="submit">Add Office</Button>
                </div>
              </form>
            </section>
          )}
          <section className="card">
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Office</th>
                    <th>Coordinates</th>
                    <th>Radius</th>
                    <th>Max Accuracy</th>
                    <th>Policies</th>
                  </tr>
                </thead>
                <tbody>
                  {offices.map((o) => (
                    <tr key={o.id}>
                      <td>
                        <div className="row-title">{o.name}</div>
                        <div className="muted-text">{o.address}</div>
                      </td>
                      <td><code>{o.latitude.toFixed(4)}, {o.longitude.toFixed(4)}</code></td>
                      <td>{o.geofenceRadiusMeters}m</td>
                      <td>{o.maxAccuracyMeters}m</td>
                      <td className="muted-text">
                        {[o.allowWebAttendance ? 'Web' : '', o.allowGpsAttendance ? 'GPS' : '', o.allowRemoteAttendance ? 'Remote' : '']
                          .filter(Boolean)
                          .join(', ')}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
        </div>
      )}

      {canManage && modal.isOpen && (
        <AttendanceModal
          employees={employees.employees}
          defaultDate={attendance.dateRange.start}
          isClosing={modal.isClosing}
          onClose={modal.close}
          onSave={async (form) => {
            await attendance.recordAttendance(form);
            await dashboard.refresh();
          }}
        />
      )}
    </div>
  );
}
