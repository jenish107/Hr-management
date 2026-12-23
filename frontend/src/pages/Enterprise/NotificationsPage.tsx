import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Bell, CheckCheck } from 'lucide-react';
import { useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { STALE_TIMES } from '../../config/queryClient';
import { queryKeys } from '../../config/queryKeys';
import { useAuth } from '../../hooks/useAuth';
import {
  enterpriseService,
  type AnnouncementItem,
  type NotifItem,
} from '../../services/enterpriseService';

export function NotificationsPage() {
  const { hasPermission } = useAuth();
  const queryClient = useQueryClient();
  const canPost = hasPermission('settings.manage');
  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');

  const overviewQuery = useQuery({
    queryKey: [...queryKeys.notifications, 'overview'],
    queryFn: ({ signal }) => enterpriseService.getNotificationsOverview(signal),
    staleTime: STALE_TIMES.SHORT,
  });

  const unreadCount = overviewQuery.data?.unreadCount ?? 0;
  const items = overviewQuery.data?.items ?? [];
  const announcements = overviewQuery.data?.announcements ?? [];

  const markAllReadMutation = useMutation({
    mutationFn: () => enterpriseService.markAllNotificationsRead(),
    onSuccess: () => {
      queryClient.setQueryData<{
        unreadCount: number;
        items: NotifItem[];
        announcements: AnnouncementItem[];
      }>([...queryKeys.notifications, 'overview'], (prev) => ({
        unreadCount: 0,
        items: (prev?.items ?? []).map((x) => ({ ...x, isRead: true })),
        announcements: prev?.announcements ?? [],
      }));
      void queryClient.invalidateQueries({ queryKey: queryKeys.notifications });
    },
  });

  const announceMutation = useMutation({
    mutationFn: (payload: { title: string; content: string; audience: string }) =>
      enterpriseService.postAnnouncement(payload),
    onSuccess: (created) => {
      queryClient.setQueryData<{
        unreadCount: number;
        items: NotifItem[];
        announcements: AnnouncementItem[];
      }>([...queryKeys.notifications, 'overview'], (prev) => ({
        unreadCount: prev?.unreadCount ?? 0,
        items: prev?.items ?? [],
        announcements: [created, ...(prev?.announcements ?? [])],
      }));
      setTitle('');
      setContent('');
    },
  });

  const handleAnnounce = (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    announceMutation.mutate({ title: title.trim(), content: content.trim(), audience: 'All' });
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Notifications' }]} />
      <section className="card stack-md">
        <div className="card-header">
          <h2>Inbox ({unreadCount} unread)</h2>
          {unreadCount > 0 && (
            <Button
              size="sm"
              variant="secondary"
              disabled={markAllReadMutation.isPending}
              onClick={() => markAllReadMutation.mutate()}
            >
              <CheckCheck size={14} />
              <span>Mark All Read</span>
            </Button>
          )}
        </div>
        {items.length === 0 ? (
          <EmptyState
            icon={<Bell size={26} />}
            title="All caught up"
            description="Approval, leave, payroll, and system notifications will appear here."
          />
        ) : (
          <div className="compact-list">
            {items.map((n) => (
              <div key={n.id} className="compact-row" style={{ opacity: n.isRead ? 0.65 : 1 }}>
                <div>
                  <div className="row-title">{n.title}</div>
                  <div className="muted-text" style={{ fontSize: 12 }}>
                    {n.message} · {new Date(n.createdAtUtc).toLocaleString()}
                  </div>
                </div>
                <code>{n.category}</code>
              </div>
            ))}
          </div>
        )}
      </section>
      {canPost && (
        <section className="card stack-md">
          <h2>Post Company Announcement</h2>
          <form className="form-grid" onSubmit={handleAnnounce}>
            <label className="form-full">
              <span>Title *</span>
              <input required value={title} onChange={(e) => setTitle(e.target.value)} />
            </label>
            <label className="form-full">
              <span>Message *</span>
              <input required value={content} onChange={(e) => setContent(e.target.value)} />
            </label>
            <div className="form-actions">
              <Button type="submit" disabled={announceMutation.isPending}>
                {announceMutation.isPending ? 'Publishing...' : 'Publish Announcement'}
              </Button>
            </div>
          </form>
        </section>
      )}
      {announcements.length > 0 && (
        <section className="card stack-md">
          <h2>Company Announcements</h2>
          {announcements.map((a) => (
            <div key={a.id} style={{ padding: 12, borderRadius: 8, border: '1px solid var(--border)' }}>
              <strong>{a.title}</strong>
              <p className="muted-text" style={{ fontSize: 13, margin: '6px 0 0' }}>{a.content}</p>
            </div>
          ))}
        </section>
      )}
    </div>
  );
}
