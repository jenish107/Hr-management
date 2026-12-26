import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Save } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { ErrorState } from '../../components/common/ErrorState';
import { Select } from '../../components/common/Select';
import { SkeletonForm } from '../../components/common/Skeleton';
import { ToggleSwitch } from '../../components/common/ToggleSwitch';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { adminService } from '../../features/admin/services/adminService';
import { useAuth } from '../../hooks/useAuth';
import type { CompanySettings } from '../../types/auth.types';

const WEEKDAYS = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];

const CURRENCY_OPTIONS = [
  { value: 'USD', label: 'USD — US Dollar' },
  { value: 'EUR', label: 'EUR — Euro' },
  { value: 'GBP', label: 'GBP — British Pound' },
  { value: 'INR', label: 'INR — Indian Rupee' },
  { value: 'CAD', label: 'CAD — Canadian Dollar' },
  { value: 'AUD', label: 'AUD — Australian Dollar' },
];

const TIMEZONE_OPTIONS = [
  { value: 'UTC', label: 'UTC' },
  { value: 'America/New_York', label: 'America/New_York (EST/EDT)' },
  { value: 'America/Chicago', label: 'America/Chicago (CST/CDT)' },
  { value: 'America/Los_Angeles', label: 'America/Los_Angeles (PST/PDT)' },
  { value: 'Europe/London', label: 'Europe/London (GMT/BST)' },
  { value: 'Asia/Kolkata', label: 'Asia/Kolkata (IST)' },
  { value: 'Asia/Singapore', label: 'Asia/Singapore (SGT)' },
];

const PAY_FREQUENCY_OPTIONS = [
  { value: 'Monthly', label: 'Monthly' },
  { value: 'Biweekly', label: 'Biweekly' },
  { value: 'Weekly', label: 'Weekly' },
];

export function CompanySettingsPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canEdit = hasPermission('settings.manage');

  const query = useQuery({
    queryKey: queryKeys.company,
    queryFn: ({ signal }) => adminService.getCompanySettings(signal),
    staleTime: STALE_TIMES.DEFAULT,
  });

  const [draft, setDraft] = useState<CompanySettings | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);

  const settings = draft ?? query.data ?? null;

  const saveMutation = useMutation({
    mutationFn: (payload: CompanySettings) => adminService.updateCompanySettings(payload),
    onSuccess: (updated) => {
      queryClient.setQueryData(queryKeys.company, updated);
      setDraft(null);
      setSuccess('Company settings saved successfully.');
      void queryClient.invalidateQueries({ queryKey: queryKeys.auditLogs.all });
    },
    onError: (err) => {
      setError(err instanceof Error ? err.message : 'Failed to save settings.');
    },
  });

  const updateSettings = (next: CompanySettings) => {
    setDraft(next);
  };

  const toggleDay = (day: string) => {
    if (!settings || !canEdit) return;
    const exists = settings.workingDays.includes(day);
    const next = exists
      ? settings.workingDays.filter((d) => d !== day)
      : [...settings.workingDays, day];
    updateSettings({ ...settings, workingDays: next });
  };

  const handleSave = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!settings || !canEdit) return;
    setError(null);
    setSuccess(null);
    saveMutation.mutate(settings);
  };

  const displayError = error ?? (query.error instanceof Error ? query.error.message : null);

  if (query.isPending) {
    return (
      <div className="stack-lg">
        <SkeletonForm fields={8} />
        <SkeletonForm fields={4} />
      </div>
    );
  }
  if (!settings) {
    return (
      <ErrorState
        title="Settings unavailable"
        message={displayError ?? 'Unable to load company settings.'}
        onRetry={() => void query.refetch()}
      />
    );
  }

  return (
    <form className="stack-lg" onSubmit={handleSave}>
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Company Settings' }]} />

      {displayError && <div className="state-box state-box--error" role="alert">{displayError}</div>}
      {success && <div className="notice-banner" role="status">{success}</div>}

      <section className="card stack-md">
        <div className="card-header">
          <h2>Company Profile</h2>
          {canEdit && (
            <Button type="submit" loading={saveMutation.isPending} loadingText="Saving...">
              <Save size={15} />
              <span>Save Settings</span>
            </Button>
          )}
        </div>

        <div className="form-grid">
          <label className="form-field">
            <span>Company Name</span>
            <input
              type="text"
              required
              disabled={!canEdit}
              value={settings.companyName}
              onChange={(e) => updateSettings({ ...settings, companyName: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Legal Name</span>
            <input
              type="text"
              disabled={!canEdit}
              value={settings.legalName}
              onChange={(e) => updateSettings({ ...settings, legalName: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Logo URL</span>
            <input
              type="url"
              disabled={!canEdit}
              placeholder="https://example.com/logo.png"
              value={settings.logoUrl}
              onChange={(e) => updateSettings({ ...settings, logoUrl: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Contact Email</span>
            <input
              type="email"
              disabled={!canEdit}
              value={settings.contactEmail}
              onChange={(e) => updateSettings({ ...settings, contactEmail: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Contact Phone</span>
            <input
              type="text"
              disabled={!canEdit}
              value={settings.contactPhone}
              onChange={(e) => updateSettings({ ...settings, contactPhone: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Website</span>
            <input
              type="text"
              disabled={!canEdit}
              value={settings.website}
              onChange={(e) => updateSettings({ ...settings, website: e.target.value })}
            />
          </label>
          <label className="form-field">
            <span>Default Timezone</span>
            <Select
              value={settings.defaultTimezone}
              disabled={!canEdit}
              options={TIMEZONE_OPTIONS}
              onChange={(val) => updateSettings({ ...settings, defaultTimezone: val })}
            />
          </label>
          <label className="form-field">
            <span>Default Currency</span>
            <Select
              value={settings.defaultCurrency}
              disabled={!canEdit}
              options={CURRENCY_OPTIONS}
              onChange={(val) => updateSettings({ ...settings, defaultCurrency: val })}
            />
          </label>
        </div>

        <div className="form-field">
          <span>Working Days</span>
          <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, marginTop: 4 }}>
            {WEEKDAYS.map((day) => {
              const active = settings.workingDays.includes(day);
              return (
                <button
                  key={day}
                  type="button"
                  disabled={!canEdit}
                  onClick={() => toggleDay(day)}
                  style={{
                    padding: '6px 12px',
                    borderRadius: 8,
                    border: `1px solid ${active ? 'var(--primary)' : 'var(--border)'}`,
                    background: active ? 'var(--primary-soft)' : 'var(--surface-muted)',
                    color: active ? 'var(--text)' : 'var(--text-muted)',
                    fontSize: 12,
                    fontWeight: 500,
                    cursor: canEdit ? 'pointer' : 'default',
                  }}
                >
                  {day.slice(0, 3)}
                </button>
              );
            })}
          </div>
        </div>
      </section>

      <section className="card stack-md">
        <div className="card-header">
          <h2>Attendance Configuration (Web + GPS)</h2>
        </div>
        <div className="form-grid">
          <label className="form-field">
            <span>Work Start Time (HH:mm)</span>
            <input
              type="text"
              disabled={!canEdit}
              value={settings.attendance.workStartTime}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  attendance: { ...settings.attendance, workStartTime: e.target.value },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Work End Time (HH:mm)</span>
            <input
              type="text"
              disabled={!canEdit}
              value={settings.attendance.workEndTime}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  attendance: { ...settings.attendance, workEndTime: e.target.value },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Default Geofence Radius (meters)</span>
            <input
              type="number"
              min={10}
              max={5000}
              disabled={!canEdit}
              value={settings.attendance.defaultGeofenceRadiusMeters}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  attendance: {
                    ...settings.attendance,
                    defaultGeofenceRadiusMeters: Number(e.target.value) || 150,
                  },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Grace Period (minutes)</span>
            <input
              type="number"
              min={0}
              max={120}
              disabled={!canEdit}
              value={settings.attendance.gracePeriodMinutes}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  attendance: {
                    ...settings.attendance,
                    gracePeriodMinutes: Number(e.target.value) || 0,
                  },
                })
              }
            />
          </label>
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 24, fontSize: 13 }}>
          <ToggleSwitch
            disabled={!canEdit}
            checked={settings.attendance.allowWebAttendance}
            label="Allow web attendance"
            description="Check in/out from browser"
            onChange={(checked) =>
              updateSettings({
                ...settings,
                attendance: { ...settings.attendance, allowWebAttendance: checked },
              })
            }
          />
          <ToggleSwitch
            disabled={!canEdit}
            checked={settings.attendance.allowGpsAttendance}
            label="Allow GPS attendance"
            description="Verify geofence location"
            onChange={(checked) =>
              updateSettings({
                ...settings,
                attendance: { ...settings.attendance, allowGpsAttendance: checked },
              })
            }
          />
          <ToggleSwitch
            disabled={!canEdit}
            checked={settings.attendance.requireGpsForOfficeStaff}
            label="Require GPS for office staff"
            description="Enforce location check for on-site employees"
            onChange={(checked) =>
              updateSettings({
                ...settings,
                attendance: {
                  ...settings.attendance,
                  requireGpsForOfficeStaff: checked,
                },
              })
            }
          />
        </div>
      </section>

      <section className="card stack-md">
        <div className="card-header">
          <h2>Payroll Preferences</h2>
        </div>
        <div className="form-grid">
          <label className="form-field">
            <span>Default Pay Frequency</span>
            <Select
              value={settings.payroll.defaultPayFrequency}
              disabled={!canEdit}
              options={PAY_FREQUENCY_OPTIONS}
              onChange={(val) =>
                updateSettings({
                  ...settings,
                  payroll: { ...settings.payroll, defaultPayFrequency: val },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Pay Day of Month</span>
            <input
              type="number"
              min={1}
              max={28}
              disabled={!canEdit}
              value={settings.payroll.payDayOfMonth}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  payroll: {
                    ...settings.payroll,
                    payDayOfMonth: Number(e.target.value) || 28,
                  },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Overtime Multiplier</span>
            <input
              type="number"
              step="0.1"
              min={1}
              max={4}
              disabled={!canEdit}
              value={settings.payroll.overtimeMultiplier}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  payroll: {
                    ...settings.payroll,
                    overtimeMultiplier: Number(e.target.value) || 1.5,
                  },
                })
              }
            />
          </label>
          <label className="form-field">
            <span>Tax Year Start Month (1–12)</span>
            <input
              type="number"
              min={1}
              max={12}
              disabled={!canEdit}
              value={settings.payroll.taxYearStartMonth}
              onChange={(e) =>
                updateSettings({
                  ...settings,
                  payroll: {
                    ...settings.payroll,
                    taxYearStartMonth: Number(e.target.value) || 1,
                  },
                })
              }
            />
          </label>
        </div>
      </section>
    </form>
  );
}
