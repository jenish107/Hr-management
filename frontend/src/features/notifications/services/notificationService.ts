import { api } from '../../../services/api';

export interface NotificationItem {
  id: number;
  recipientUserId: number;
  title: string;
  message: string;
  type: string;
  category: string;
  module: string;
  referenceId?: number | null;
  linkUrl?: string | null;
  isRead: boolean;
  readAtUtc?: string | null;
  createdAtUtc: string;
}

export interface NotificationsResponse {
  unreadCount: number;
  items: NotificationItem[];
}

export const notificationService = {
  getAll: (page = 1, pageSize = 20, signal?: AbortSignal) =>
    api.get<NotificationsResponse>(`/api/notifications?page=${page}&pageSize=${pageSize}`, {
      signal,
    }),

  getUnreadCount: (signal?: AbortSignal) =>
    api.get<{ unreadCount: number }>('/api/notifications/unread-count', { signal }),

  markRead: (id: number) => api.patch<NotificationItem>(`/api/notifications/${id}/read`, {}),

  markAllRead: () => api.patch<{ updated: number }>('/api/notifications/read-all', {}),

  remove: (id: number) => api.delete<{ deleted: boolean }>(`/api/notifications/${id}`),
};

