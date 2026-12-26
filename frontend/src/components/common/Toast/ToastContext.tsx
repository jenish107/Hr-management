import { AlertTriangle, CheckCircle2, Info, X, XCircle } from 'lucide-react';
import { useCallback, useMemo, useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { Spinner } from '../Loading';
import styles from './Toast.module.css';
import { ToastContext, type ToastItem, type ToastTone } from './toastContextInstance';

const DEFAULT_DURATION_MS = 4000;

export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);
  const timersRef = useRef<Map<string, number>>(new Map());
  const counterRef = useRef(0);

  const dismiss = useCallback((id: string) => {
    const timer = timersRef.current.get(id);
    if (timer !== undefined) {
      window.clearTimeout(timer);
      timersRef.current.delete(id);
    }
    setToasts((prev) => prev.filter((item) => item.id !== id));
  }, []);

  const notify = useCallback(
    (message: string, tone: ToastTone = 'info', durationMs = DEFAULT_DURATION_MS): string => {
      const normalized = message.trim();
      let existingId = '';

      setToasts((prev) => {
        const duplicate = prev.find((t) => t.message === normalized && t.tone === tone);
        if (duplicate) {
          existingId = duplicate.id;
          return prev;
        }
        const id = `toast-${++counterRef.current}`;
        existingId = id;
        const next = [...prev.slice(-4), { id, tone, message: normalized, durationMs }];
        return next;
      });

      if (existingId && tone !== 'loading' && durationMs > 0) {
        const oldTimer = timersRef.current.get(existingId);
        if (oldTimer !== undefined) window.clearTimeout(oldTimer);
        const timer = window.setTimeout(() => dismiss(existingId), durationMs);
        timersRef.current.set(existingId, timer);
      }

      return existingId;
    },
    [dismiss],
  );

  const value = useMemo(
    () => ({
      notify,
      success: (message: string, durationMs?: number) => notify(message, 'success', durationMs),
      error: (message: string, durationMs?: number) => notify(message, 'error', durationMs ?? 5500),
      warning: (message: string, durationMs?: number) => notify(message, 'warning', durationMs),
      info: (message: string, durationMs?: number) => notify(message, 'info', durationMs),
      dismiss,
    }),
    [notify, dismiss],
  );

  const renderIcon = (tone: ToastTone) => {
    switch (tone) {
      case 'success':
        return <CheckCircle2 size={17} className={`${styles.icon} ${styles.iconSuccess}`} aria-hidden="true" />;
      case 'error':
        return <XCircle size={17} className={`${styles.icon} ${styles.iconError}`} aria-hidden="true" />;
      case 'warning':
        return <AlertTriangle size={17} className={`${styles.icon} ${styles.iconWarning}`} aria-hidden="true" />;
      case 'loading':
        return <Spinner size="xs" color="var(--primary)" label="Loading" className={styles.icon} />;
      default:
        return <Info size={17} className={`${styles.icon} ${styles.iconInfo}`} aria-hidden="true" />;
    }
  };

  return (
    <ToastContext.Provider value={value}>
      {children}
      {createPortal(
        <div className={styles.container} aria-live="polite" aria-relevant="additions">
          {toasts.map((toast) => (
            <div
              key={toast.id}
              role={toast.tone === 'error' ? 'alert' : 'status'}
              className={[
                styles.toast,
                toast.tone === 'success' ? styles.toastSuccess : '',
                toast.tone === 'error' ? styles.toastError : '',
                toast.tone === 'warning' ? styles.toastWarning : '',
                toast.tone === 'info' ? styles.toastInfo : '',
              ]
                .filter(Boolean)
                .join(' ')}
            >
              {renderIcon(toast.tone)}
              <div className={styles.message}>{toast.message}</div>
              <button
                type="button"
                className={styles.closeBtn}
                onClick={() => dismiss(toast.id)}
                aria-label="Dismiss notification"
              >
                <X size={15} />
              </button>
            </div>
          ))}
        </div>,
        document.body,
      )}
    </ToastContext.Provider>
  );
}

