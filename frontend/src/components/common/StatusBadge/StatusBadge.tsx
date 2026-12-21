interface StatusBadgeProps {
  status: string;
}

const TONE_MAP: Record<string, string> = {
  Active: 'success',
  Approved: 'success',
  Present: 'success',
  Remote: 'info',
  Probation: 'warning',
  Pending: 'warning',
  Late: 'warning',
  HalfDay: 'warning',
  OnLeave: 'neutral',
  Inactive: 'danger',
  Rejected: 'danger',
  Absent: 'danger',
};

const LABEL_MAP: Record<string, string> = {
  OnLeave: 'On Leave',
  HalfDay: 'Half Day',
};

export function StatusBadge({ status }: StatusBadgeProps) {
  const tone = TONE_MAP[status] ?? 'neutral';
  const label = LABEL_MAP[status] ?? status;

  return <span className={`badge badge--${tone}`}>{label}</span>;
}

