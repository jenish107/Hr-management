import { useCallback, useEffect, useRef, useState } from 'react';

export function useModal(closeDurationMs = 200) {
  const [isOpen, setIsOpen] = useState(false);
  const [isClosing, setIsClosing] = useState(false);
  const timerRef = useRef<number | null>(null);

  const clearPendingTimer = useCallback(() => {
    if (timerRef.current !== null) {
      window.clearTimeout(timerRef.current);
      timerRef.current = null;
    }
  }, []);

  useEffect(() => clearPendingTimer, [clearPendingTimer]);

  const open = useCallback(() => {
    clearPendingTimer();
    setIsClosing(false);
    setIsOpen(true);
  }, [clearPendingTimer]);

  const close = useCallback(() => {
    if (!isOpen || isClosing) return;
    setIsClosing(true);
    clearPendingTimer();
    timerRef.current = window.setTimeout(() => {
      setIsOpen(false);
      setIsClosing(false);
      timerRef.current = null;
    }, closeDurationMs);
  }, [isOpen, isClosing, closeDurationMs, clearPendingTimer]);

  return { isOpen, isClosing, open, close };
}

