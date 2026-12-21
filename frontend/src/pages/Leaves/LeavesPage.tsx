import { Check, Plus, X } from 'lucide-react';
import { Button } from '../../components/common/Button';
import { StatusBadge } from '../../components/common/StatusBadge';
import { LeaveRequestModal } from '../../features/leaves/components/LeaveRequestModal';
import { useAuth } from '../../hooks/useAuth';
import { useHrApp } from '../../hooks/useHrApp';
import { useModal } from '../../hooks/useModal';
import { LEAVE_FILTER_TABS } from '../../utils/constants';

export function LeavesPage() {
  const { user } = useAuth();
  const isHr = user?.role === 'HR';
  const { leaves, employees, dashboard } = useHrApp();
  const modal = useModal();

  const handleReview = async (id: number, status: 'Approved' | 'Rejected', note: string) => {
    await leaves.reviewLeaveRequest(id, status, note);
    await Promise.all([dashboard.refresh(), employees.loadEmployees()]);
  };

  return (
    <div className="stack-lg">
      <div className="toolbar card">
        <div className="tab-group">
          {LEAVE_FILTER_TABS.map((tab) => (
            <button
              key={tab.label}
              type="button"
              className={`tab-btn ${leaves.statusFilter === tab.value ? 'tab-btn--active' : ''}`}
              onClick={() => leaves.setStatusFilter(tab.value)}
            >
              {tab.label}
            </button>
          ))}
        </div>

        <Button
          disabled={employees.employees.length === 0}
          onClick={modal.open}
        >
          <Plus size={16} />
          <span>Request Leave</span>
        </Button>
      </div>

      {leaves.error && <div className="state-box state-box--error">{leaves.error}</div>}

      <div className="card">
        <div className="card-header">
          <h2>Leave Requests</h2>
          <span className="muted-text">{leaves.leaves.length} requests</span>
        </div>

        {leaves.loading && leaves.leaves.length === 0 ? (
          <div className="state-box">Loading leave requests...</div>
        ) : leaves.leaves.length === 0 ? (
          <div className="state-box">No leave requests in this view.</div>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Employee</th>
                  <th>Type</th>
                  <th>Dates</th>
                  <th>Days</th>
                  <th>Reason</th>
                  <th>Status</th>
                  <th className="text-right">Review</th>
                </tr>
              </thead>
              <tbody>
                {leaves.leaves.map((leave) => (
                  <tr key={leave.id}>
                    <td>
                      <div className="row-title">{leave.employeeName}</div>
                      <div className="muted-text">{leave.departmentName}</div>
                    </td>
                    <td>{leave.leaveType}</td>
                    <td>
                      {leave.startDate} to {leave.endDate}
                    </td>
                    <td>{leave.totalDays}d</td>
                    <td className="reason-cell">{leave.reason}</td>
                    <td><StatusBadge status={leave.status} /></td>
                    <td className="text-right">
                      {leave.status === 'Pending' ? (
                        isHr ? (
                          <div className="row-actions">
                            <Button
                              size="sm"
                              variant="success"
                              onClick={() => void handleReview(leave.id, 'Approved', 'Approved by HR')}
                            >
                              <Check size={14} />
                              <span>Approve</span>
                            </Button>
                            <Button
                              size="sm"
                              variant="danger"
                              onClick={() => void handleReview(leave.id, 'Rejected', 'Declined by HR')}
                            >
                              <X size={14} />
                              <span>Reject</span>
                            </Button>
                          </div>
                        ) : (
                          <span className="muted-text">Awaiting HR</span>
                        )
                      ) : (
                        <span className="muted-text">
                          {leave.reviewedBy ? `By ${leave.reviewedBy}` : 'Reviewed'}
                        </span>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {modal.isOpen && (
        <LeaveRequestModal
          employees={employees.employees}
          isClosing={modal.isClosing}
          onClose={modal.close}
          onSubmit={async (form) => {
            await leaves.submitLeaveRequest(form);
            await dashboard.refresh();
          }}
        />
      )}
    </div>
  );
}

