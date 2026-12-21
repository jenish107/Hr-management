import type { ReactNode } from 'react';

interface StatCardProps {
  title: string;
  value: string | number;
  subtitle?: string;
  icon: ReactNode;
  accent?: 'indigo' | 'emerald' | 'amber' | 'rose' | 'sky';
}

export function StatCard({ title, value, subtitle, icon, accent = 'indigo' }: StatCardProps) {
  return (
    <div className="stat-card">
      <div className="stat-content">
        <span className="stat-title">{title}</span>
        <strong className="stat-value">{value}</strong>
        {subtitle && <span className="stat-subtitle">{subtitle}</span>}
      </div>
      <div className={`stat-icon stat-icon--${accent}`} aria-hidden="true">
        {icon}
      </div>
    </div>
  );
}
