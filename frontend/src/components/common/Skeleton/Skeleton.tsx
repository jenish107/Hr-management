import type { CSSProperties } from 'react';
import styles from './Skeleton.module.css';

interface BaseSkeletonProps {
  className?: string;
  style?: CSSProperties;
}

export interface SkeletonTextProps extends BaseSkeletonProps {
  lines?: number;
  width?: string | number;
  height?: number;
}

export function SkeletonText({
  lines = 1,
  width = '100%',
  height = 12,
  className = '',
  style,
}: SkeletonTextProps) {
  if (lines <= 1) {
    return (
      <div
        className={`${styles.skeleton} ${styles.textLine} ${className}`}
        style={{ width, height, ...style }}
        aria-hidden="true"
      />
    );
  }

  return (
    <div className={`${styles.textGroup} ${className}`} aria-hidden="true">
      {Array.from({ length: lines }).map((_, idx) => (
        <div
          key={idx}
          className={`${styles.skeleton} ${styles.textLine}`}
          style={{
            width: idx === lines - 1 ? '65%' : width,
            height,
            ...style,
          }}
        />
      ))}
    </div>
  );
}

export interface SkeletonAvatarProps extends BaseSkeletonProps {
  size?: number;
}

export function SkeletonAvatar({ size = 36, className = '', style }: SkeletonAvatarProps) {
  return (
    <div
      className={`${styles.skeleton} ${styles.avatar} ${className}`}
      style={{ width: size, height: size, ...style }}
      aria-hidden="true"
    />
  );
}

export interface SkeletonCardProps extends BaseSkeletonProps {
  lines?: number;
  showIcon?: boolean;
}

export function SkeletonCard({
  lines = 2,
  showIcon = true,
  className = '',
  style,
}: SkeletonCardProps) {
  return (
    <div className={`${styles.card} ${className}`} style={style} aria-hidden="true">
      <div className={styles.cardTop}>
        <div style={{ flex: 1, display: 'flex', flexDirection: 'column', gap: 10 }}>
          <SkeletonText width="48%" height={11} />
          <SkeletonText width="36%" height={24} />
        </div>
        {showIcon && (
          <div className={styles.skeleton} style={{ width: 40, height: 40, borderRadius: 10 }} />
        )}
      </div>
      {lines > 0 && <SkeletonText lines={lines} height={11} />}
    </div>
  );
}

export interface SkeletonTableRowProps {
  columns: number;
  showAvatar?: boolean;
}

export function SkeletonTableRow({ columns, showAvatar = false }: SkeletonTableRowProps) {
  return (
    <tr className={styles.tableRow} aria-hidden="true">
      {Array.from({ length: columns }).map((_, idx) => (
        <td key={idx} className={styles.tableCell}>
          {showAvatar && idx === 1 ? (
            <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
              <SkeletonAvatar size={32} />
              <div style={{ flex: 1, minWidth: 90 }}>
                <SkeletonText lines={2} height={10} />
              </div>
            </div>
          ) : (
            <SkeletonText
              width={idx === columns - 1 ? '60%' : idx === 0 ? '70%' : '82%'}
              height={12}
            />
          )}
        </td>
      ))}
    </tr>
  );
}

export interface SkeletonTableProps {
  rows?: number;
  columns?: number;
  showAvatar?: boolean;
  label?: string;
}

export function SkeletonTable({
  rows = 6,
  columns = 5,
  showAvatar = false,
  label = 'Loading table data',
}: SkeletonTableProps) {
  return (
    <div className="table-wrap" role="status" aria-busy="true" aria-label={label}>
      <table className="data-table">
        <thead>
          <tr>
            {Array.from({ length: columns }).map((_, idx) => (
              <th key={idx}>
                <SkeletonText width="65%" height={10} />
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {Array.from({ length: rows }).map((_, idx) => (
            <SkeletonTableRow key={idx} columns={columns} showAvatar={showAvatar} />
          ))}
        </tbody>
      </table>
      <span className="sr-only">{label}</span>
    </div>
  );
}

export function SkeletonDashboard() {
  return (
    <div className="stack-lg" role="status" aria-busy="true" aria-label="Loading dashboard">
      <div className="card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 16 }}>
        <div style={{ flex: 1, minWidth: 220, display: 'flex', flexDirection: 'column', gap: 10 }}>
          <SkeletonText width="42%" height={20} />
          <SkeletonText width="58%" height={12} />
        </div>
        <div style={{ display: 'flex', gap: 8 }}>
          <div className={styles.skeleton} style={{ width: 98, height: 34, borderRadius: 8 }} />
          <div className={styles.skeleton} style={{ width: 88, height: 34, borderRadius: 8 }} />
          <div className={styles.skeleton} style={{ width: 92, height: 34, borderRadius: 8 }} />
        </div>
      </div>

      <div className="stats-grid">
        {Array.from({ length: 5 }).map((_, idx) => (
          <SkeletonCard key={idx} lines={1} />
        ))}
      </div>

      <div className="dashboard-split">
        <div className={styles.card} style={{ minHeight: 250 }}>
          <SkeletonText width="36%" height={16} />
          <SkeletonText width="26%" height={11} />
          <div className={styles.skeleton} style={{ flex: 1, minHeight: 165, borderRadius: 10, marginTop: 8 }} />
        </div>
        <div className={styles.card} style={{ minHeight: 250 }}>
          <SkeletonText width="42%" height={16} />
          <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 24, flex: 1, padding: '12px 0' }}>
            <div className={styles.skeleton} style={{ width: 132, height: 132, borderRadius: '50%' }} />
            <div style={{ flex: 1, maxWidth: 140 }}>
              <SkeletonText lines={4} height={12} />
            </div>
          </div>
        </div>
      </div>

      <div className={styles.card}>
        <SkeletonText width="24%" height={16} style={{ marginBottom: 8 }} />
        <SkeletonTable rows={4} columns={5} showAvatar />
      </div>
      <span className="sr-only">Loading dashboard analytics</span>
    </div>
  );
}

export interface SkeletonFormProps {
  fields?: number;
}

export function SkeletonForm({ fields = 6 }: SkeletonFormProps) {
  return (
    <div className={styles.card} role="status" aria-busy="true" aria-label="Loading form">
      <SkeletonText width="28%" height={18} style={{ marginBottom: 6 }} />
      <div className={styles.formGrid}>
        {Array.from({ length: fields }).map((_, idx) => (
          <div key={idx} className={styles.formField}>
            <SkeletonText width="38%" height={11} />
            <div className={styles.skeleton} style={{ width: '100%', height: 38, borderRadius: 8 }} />
          </div>
        ))}
      </div>
      <span className="sr-only">Loading form fields</span>
    </div>
  );
}

export interface SkeletonListProps {
  rows?: number;
  showAvatar?: boolean;
}

export function SkeletonList({ rows = 5, showAvatar = true }: SkeletonListProps) {
  return (
    <div className={styles.list} role="status" aria-busy="true" aria-label="Loading list">
      {Array.from({ length: rows }).map((_, idx) => (
        <div key={idx} className={styles.listRow}>
          <div className={styles.listRowLeft}>
            {showAvatar && <SkeletonAvatar size={32} />}
            <div style={{ flex: 1, maxWidth: 280 }}>
              <SkeletonText lines={2} height={11} />
            </div>
          </div>
          <div className={styles.skeleton} style={{ width: 68, height: 22, borderRadius: 999 }} />
        </div>
      ))}
      <span className="sr-only">Loading list items</span>
    </div>
  );
}

