import { useContext } from 'react';
import { HrDataContext, type HrDataContextValue } from '../context/hrDataContextInstance';

export function useHrApp(): HrDataContextValue {
  const ctx = useContext(HrDataContext);
  if (!ctx) {
    throw new Error('useHrApp must be used within HrDataProvider.');
  }
  return ctx;
}
