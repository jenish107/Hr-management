import { AlertTriangle, RotateCw } from 'lucide-react';
import { Button } from '../Button';

export interface ErrorStateProps {
  title?: string;
  message: string;
  onRetry?: () => void;
  retryLabel?: string;
}

export function ErrorState({
  title = 'Something went wrong',
  message,
  onRetry,
  retryLabel = 'Try Again',
}: ErrorStateProps) {
  return (
    <div className="state-box state-box--error" role="alert">
      <AlertTriangle size={24} aria-hidden="true" />
      <div style={{ fontSize: 15, fontWeight: 600 }}>{title}</div>
      <div style={{ fontSize: 13, maxWidth: 420 }}>{message}</div>
      {onRetry && (
        <Button variant="secondary" size="sm" onClick={onRetry}>
          <RotateCw size={14} aria-hidden="true" />
          <span>{retryLabel}</span>
        </Button>
      )}
    </div>
  );
}

