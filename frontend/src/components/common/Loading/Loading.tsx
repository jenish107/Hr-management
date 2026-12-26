import type { ReactNode } from 'react';
import styles from './Loading.module.css';

export type SpinnerSize = 'xs' | 'sm' | 'md' | 'lg';

const SIZE_MAP: Record<SpinnerSize, { px: number; border: number }> = {
  xs: { px: 12, border: 2 },
  sm: { px: 15, border: 2 },
  md: { px: 22, border: 2.5 },
  lg: { px: 32, border: 3 },
};

export interface SpinnerProps {
  size?: SpinnerSize;
  color?: string;
  label?: string;
  className?: string;
}

export function Spinner({ size = 'sm', color, label = 'Loading', className = '' }: SpinnerProps) {
  const { px, border } = SIZE_MAP[size];
  return (
    <span
      className={`${styles.spinner} ${className}`}
      style={{
        width: px,
        height: px,
        borderWidth: border,
        color,
      }}
      role="status"
      aria-label={label}
    />
  );
}

export function ButtonLoader({ size = 'xs' }: { size?: SpinnerSize }) {
  return <Spinner size={size} label="Processing" />;
}

export interface InlineLoaderProps {
  label?: string;
  size?: SpinnerSize;
}

export function InlineLoader({ label = 'Loading...', size = 'xs' }: InlineLoaderProps) {
  return (
    <span className={styles.inlineLoader} role="status" aria-live="polite">
      <Spinner size={size} color="var(--primary)" label={label} />
      <span>{label}</span>
    </span>
  );
}

export interface PageLoaderProps {
  label?: string;
}

export function PageLoader({ label = 'Loading page...' }: PageLoaderProps) {
  return (
    <div className={styles.pageLoader} role="status" aria-live="polite">
      <Spinner size="lg" color="var(--primary)" label={label} />
      <span>{label}</span>
    </div>
  );
}

export interface FullScreenLoaderProps {
  label?: string;
}

export function FullScreenLoader({ label = 'Verifying session...' }: FullScreenLoaderProps) {
  return (
    <div className={styles.fullScreenLoader} role="status" aria-live="polite">
      <Spinner size="lg" color="var(--primary)" label={label} />
      <span>{label}</span>
    </div>
  );
}

export interface TableLoaderProps {
  loading: boolean;
  label?: string;
  children: ReactNode;
}

export function TableLoader({ loading, label = 'Updating table...', children }: TableLoaderProps) {
  return (
    <div className={styles.tableLoaderWrap}>
      {loading && (
        <div className={styles.tableLoaderOverlay} role="status" aria-live="polite">
          <div className={styles.tableLoaderPill}>
            <Spinner size="xs" color="var(--primary)" label={label} />
            <span>{label}</span>
          </div>
        </div>
      )}
      {children}
    </div>
  );
}

