import { CheckCircle2, Plus, Trash2 } from 'lucide-react';
import { useState } from 'react';
import { Button } from '../../components/common/Button';
import { DatePicker } from '../../components/common/DatePicker';
import { StatusBadge } from '../../components/common/StatusBadge';
import { AttendanceModal } from '../../features/attendance/components/AttendanceModal';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import { getTodayIsoDate } from '../../utils/formatDate';

export function AttendancePage() {
  const { user } = useAuth();
  const isHr = user?.role === 'HR';
  const { attendance, employees, dashboard } = useHrApp();
  const modal = useModal();

  const [markingSelf, setMarkingSelf] = useState(false);
  const [selfMessage, setSelfMessage] = useState<string | null>(null);
  const [selfError, setSelfError] = useState<string | null>(null);
  const [todayIso] = useState(() => getTodayIsoDate());

  const myEmployee = employees.employees.find(
    (emp) => emp.email.toLowerCase() === (user?.email.toLowerCase() ?? ''),
  );
  const myTodayRecord = myEmployee
    ? attendance.records.find(
        (rec) => rec.employeeId === myEmployee.id && rec.date === todayIso,
      )
    : undefined;

  const handleSelfAttendance = async () => {
    setMarkingSelf(true);
    setSelfError(null);
    setSelfMessage(null);
    try {
      const res = await attendance.recordSelfAttendance();
      await Promise.all([dashboard.refresh(), employees.loadEmployees()]);

      if (res.action === 'CheckedIn') {
        setSelfMessage(`Attendance recorded! Checked in at ${res.record.checkInTime}.`);
      } else if (res.action === 'CheckedOut') {
        setSelfMessage(`Checked out at ${res.record.checkOutTime}.`);
      } else {
        setSelfMessage(
          `Today's attendance is already complete (${res.record.checkInTime} – ${res.record.checkOutTime}).`,
        );
      }
    } catch (err) {
      setSelfError(err instanceof Error ? err.message : 'Unable to record attendance.');
    } finally {
      setMarkingSelf(false);
    }
  };

  const selfButtonLabel = !myTodayRecord
    ? 'Mark Attendance (Check In)'
    : !myTodayRecord.checkOutTime
      ? 'Check Out Now'
      : 'Attendance Marked Today';

  const selfCompleted = Boolean(myTodayRecord?.checkInTime && myTodayRecord?.checkOutTime);

  return (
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
          {(attendance.dateRange.start || attendance.dateRange.end) && (
            <Button
              variant="secondary"
              onClick={() => attendance.setDateRange({ start: '', end: '' })}
            >
              Show All Dates
            </Button>
          )}
        </div>

        {isHr ? (
          <Button
            disabled={employees.employees.length === 0}
            onClick={modal.open}
          >
            <Plus size={16} />
            <span>Mark Attendance</span>
          </Button>
        ) : (
          <Button
            disabled={markingSelf || selfCompleted}
            onClick={() => void handleSelfAttendance()}
          >
            <CheckCircle2 size={16} />
            <span>{markingSelf ? 'Recording...' : selfButtonLabel}</span>
          </Button>
        )}
      </div>

      {selfMessage && <div className="card">{selfMessage}</div>}
      {selfError && <div className="state-box state-box--error">{selfError}</div>}
      {attendance.error && <div className="state-box state-box--error">{attendance.error}</div>}

      <div className="card">
        <div className="card-header">
          <h2>Attendance Log</h2>
          <span className="muted-text">{attendance.records.length} entries</span>
        </div>

        {attendance.loading && attendance.records.length === 0 ? (
          <div className="state-box">Loading attendance log...</div>
        ) : attendance.records.length === 0 ? (
          <div className="state-box">No attendance logs found for the selected date.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>Employee</th>
                  {isHr && <th>Department</th>}
                  <th>Check In</th>
                  <th>Check Out</th>
                  <th>Status</th>
                  <th>Notes</th>
                  {isHr && <th className="text-right">Action</th>}
                </tr>
              </thead>
              <tbody>
                {attendance.records.map((rec) => (
                  <tr key={rec.id}>
                    <td>{rec.date}</td>
                    <td>
                      <div className="row-title">{rec.employeeName}</div>
                      <div className="muted-text">{rec.employeeCode}</div>
                    </td>
                    {isHr && <td>{rec.departmentName}</td>}
                    <td>{rec.checkInTime || '—'}</td>
                    <td>{rec.checkOutTime || '—'}</td>
                    <td><StatusBadge status={rec.status} /></td>
                    <td>{rec.notes || '—'}</td>
                    {isHr && (
                      <td className="text-right">
                        <button
                          type="button"
                          className="icon-btn icon-btn--danger"
                          title="Delete record"
                          onClick={() => {
                            void attendance
                              .deleteAttendance(rec.id)
                              .then(() => dashboard.refresh());
                          }}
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
      </div>

      {isHr && modal.isOpen && (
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
