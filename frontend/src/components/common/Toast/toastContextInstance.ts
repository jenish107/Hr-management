import { createContext } from 'react';

export type ToastTone = 'success' | 'error' | 'warning' | 'info' | 'loading';

export interface ToastItem {
  id: string;
  tone: ToastTone;
  message: string;
  durationMs?: number;
}

export interface ToastContextValue {
  notify: (message: string, tone?: ToastTone, durationMs?: number) => string;
  success: (message: string, durationMs?: number) => string;
  error: (message: string, durationMs?: number) => string;
  warning: (message: string, durationMs?: number) => string;
  info: (message: string, durationMs?: number) => string;
  dismiss: (id: string) => void;
}

export const ToastContext = createContext<ToastContextValue | null>(null);

