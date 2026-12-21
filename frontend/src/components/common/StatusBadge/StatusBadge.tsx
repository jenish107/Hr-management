interface StatusBadgeProps {
  status: string;
}

const TONE_MAP: Record<string, string> = {
  Active: 'success',
  Approved: 'success',
  Present: 'success',
  Completed: 'success',
  Paid: 'success',
  Remote: 'info',
  Finalized: 'info',
  Probation: 'warning',
  Pending: 'warning',
  Late: 'warning',
  HalfDay: 'warning',
  Draft: 'warning',
  OnLeave: 'neutral',
  Inactive: 'danger',
  Rejected: 'danger',
  Absent: 'danger',
  Archived: 'danger',
};

const LABEL_MAP: Record<string, string> = {
  OnLeave: 'On Leave',
  HalfDay: 'Half Day',
};

export function StatusBadge({ status }: StatusBadgeProps) {
  const tone = TONE_MAP[status] ?? 'neutral';
  const label = LABEL_MAP[status] ?? status;

  return (
    <span className={`badge badge--${tone}`}>
      <span
        aria-hidden="true"
        style={{
          width: 6,
          height: 6,
          borderRadius: 999,
          background: 'currentColor',
          flexShrink: 0,
        }}
      />
      <span>{label}</span>
    </span>
  );
}
