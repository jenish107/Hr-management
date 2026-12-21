import type { ReactNode } from 'react';

interface EmptyStateProps {
  icon?: ReactNode;
  title: string;
  description: string;
  action?: ReactNode;
}

export function EmptyState({ icon, title, description, action }: EmptyStateProps) {
  return (
    <div
      style={{
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'center',
        justifyContent: 'center',
        textAlign: 'center',
        padding: '36px 20px',
        gap: 10,
        color: 'var(--text-muted)',
      }}
    >
      {icon && <div style={{ opacity: 0.7 }}>{icon}</div>}
      <div style={{ fontSize: 15, fontWeight: 600, color: 'var(--text)' }}>{title}</div>
      <div style={{ fontSize: 13, maxWidth: 380 }}>{description}</div>
      {action && <div style={{ marginTop: 6 }}>{action}</div>}
    </div>
  );
}

