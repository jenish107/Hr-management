import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useEffect, useRef, useState } from 'react';
import { env } from '../../../config/env';
import { STALE_TIMES } from '../../../config/queryClient';
import { queryKeys } from '../../../config/queryKeys';
import { useAuth } from '../../../hooks/useAuth';
import { getStoredToken } from '../../../services/api';
import {
  notificationService,
  type NotificationItem,
  type NotificationsResponse,
} from '../services/notificationService';

export function useNotifications() {
  const { isAuthenticated } = useAuth();
  const queryClient = useQueryClient();
  const [liveToast, setLiveToast] = useState<NotificationItem | null>(null);
  const toastTimerRef = useRef<number | null>(null);

  const notificationsQuery = useQuery({
    queryKey: queryKeys.notifications,
    queryFn: ({ signal }) => notificationService.getAll(1, 20, signal),
    enabled: isAuthenticated,
    staleTime: STALE_TIMES.SHORT,
  });

  const markReadMutation = useMutation({
    mutationFn: (id: number) => notificationService.markRead(id),
    onSuccess: (updated) => {
      queryClient.setQueryData<NotificationsResponse>(queryKeys.notifications, (prev) => {
        if (!prev) return prev;
        const wasUnread = prev.items.find((i) => i.id === updated.id)?.isRead === false;
        return {
          unreadCount: wasUnread ? Math.max(0, prev.unreadCount - 1) : prev.unreadCount,
          items: prev.items.map((item) => (item.id === updated.id ? updated : item)),
        };
      });
    },
  });

  const markAllReadMutation = useMutation({
    mutationFn: () => notificationService.markAllRead(),
    onSuccess: () => {
      queryClient.setQueryData<NotificationsResponse>(queryKeys.notifications, (prev) => {
        if (!prev) return prev;
        return {
          unreadCount: 0,
          items: prev.items.map((item) => ({ ...item, isRead: true })),
        };
      });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: number) => notificationService.remove(id),
    onSuccess: (_, id) => {
      queryClient.setQueryData<NotificationsResponse>(queryKeys.notifications, (prev) => {
        if (!prev) return prev;
        const target = prev.items.find((i) => i.id === id);
        return {
          unreadCount:
            target && !target.isRead ? Math.max(0, prev.unreadCount - 1) : prev.unreadCount,
          items: prev.items.filter((item) => item.id !== id),
        };
      });
    },
  });

  // Authenticated SSE stream using fetch + ReadableStream (never exposes JWT in URL query params).
  useEffect(() => {
    if (!isAuthenticated) return;

    const controller = new AbortController();
    let reconnectAttempt = 0;
    let reconnectTimer: number | null = null;
    let isDisposed = false;

    const showToast = (item: NotificationItem) => {
      setLiveToast(item);
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
      toastTimerRef.current = window.setTimeout(() => setLiveToast(null), 5000);
    };

    const connect = async () => {
      if (isDisposed) return;
      const token = getStoredToken();
      if (!token) return;

      try {
        const res = await fetch(`${env.apiBaseUrl}/api/notifications/stream`, {
          method: 'GET',
          headers: {
            Accept: 'text/event-stream',
            Authorization: `Bearer ${token}`,
          },
          signal: controller.signal,
        });

        if (res.status === 401 || res.status === 403) {
          // Stop SSE reconnection loop when authentication expires or is revoked.
          isDisposed = true;
          return;
        }

        if (!res.ok || !res.body) {
          throw new Error(`SSE stream failed (${res.status})`);
        }

        // Catch up any notifications missed while disconnected.
        if (reconnectAttempt > 0) {
          void queryClient.invalidateQueries({ queryKey: queryKeys.notifications });
        }
        reconnectAttempt = 0;

        const reader = res.body.getReader();
        const decoder = new TextDecoder();
        let buffer = '';

        while (!isDisposed) {
          const { done, value } = await reader.read();
          if (done) break;

          buffer += decoder.decode(value, { stream: true });
          const frames = buffer.split('\n\n');
          buffer = frames.pop() ?? '';

          for (const frame of frames) {
            if (!frame.includes('event: notification')) continue;
            const dataLine = frame
              .split('\n')
              .find((line) => line.startsWith('data:'));
            if (!dataLine) continue;

            try {
              const incoming = JSON.parse(dataLine.slice(5).trim()) as NotificationItem;
              queryClient.setQueryData<NotificationsResponse>(queryKeys.notifications, (prev) => {
                const items = prev?.items ?? [];
                if (items.some((i) => i.id === incoming.id)) return prev;
                return {
                  unreadCount: (prev?.unreadCount ?? 0) + (incoming.isRead ? 0 : 1),
                  items: [incoming, ...items].slice(0, 50),
                };
              });
              showToast(incoming);
            } catch {
              // Ignore malformed frames
            }
          }
        }
      } catch {
        if (isDisposed || controller.signal.aborted) return;
      }

      if (!isDisposed) {
        reconnectAttempt = Math.min(reconnectAttempt + 1, 5);
        const delayMs = Math.min(30000, 1500 * 2 ** (reconnectAttempt - 1));
        reconnectTimer = window.setTimeout(() => void connect(), delayMs);
      }
    };

    void connect();

    return () => {
      isDisposed = true;
      controller.abort();
      if (reconnectTimer) window.clearTimeout(reconnectTimer);
      if (toastTimerRef.current) window.clearTimeout(toastTimerRef.current);
    };
  }, [isAuthenticated, queryClient]);

  return {
    items: notificationsQuery.data?.items ?? [],
    unreadCount: notificationsQuery.data?.unreadCount ?? 0,
    isLoading: notificationsQuery.isLoading,
    liveToast,
    dismissToast: () => setLiveToast(null),
    markRead: (id: number) => markReadMutation.mutate(id),
    markAllRead: () => markAllReadMutation.mutate(),
    deleteNotification: (id: number) => deleteMutation.mutate(id),
  };
}

