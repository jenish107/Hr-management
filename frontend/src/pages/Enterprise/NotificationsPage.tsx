import { Bell, CheckCheck } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { useAuth } from '../../hooks/useAuth';
import { api } from '../../services/api';

interface Notif { id: number; title: string; message: string; category: string; isRead: boolean; createdAtUtc: string; }
interface Announcement { id: number; title: string; content: string; createdByName: string; createdAtUtc: string; }

export function NotificationsPage() {
  const { hasPermission } = useAuth();
  const canPost = hasPermission('settings.manage');
  const [unreadCount, setUnreadCount] = useState(0);
  const [items, setItems] = useState<Notif[]>([]);
  const [announcements, setAnnouncements] = useState<Announcement[]>([]);
  const [title, setTitle] = useState('');
  const [content, setContent] = useState('');

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<{ unreadCount: number; items: Notif[] }>('/api/notifications').catch(() => ({ unreadCount: 0, items: [] })),
      api.get<Announcement[]>('/api/notifications/announcements').catch(() => []),
    ]).then(([n, a]) => {
      if (!active) return;
      setUnreadCount(n.unreadCount);
      setItems(n.items);
      setAnnouncements(a);
    });
    return () => { active = false; };
  }, []);

  const markAllRead = async () => {
    await api.post('/api/notifications/read-all', {});
    setItems((prev) => prev.map((x) => ({ ...x, isRead: true })));
    setUnreadCount(0);
  };

  const handleAnnounce = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    const created = await api.post<Announcement>('/api/notifications/announcements', { title: title.trim(), content: content.trim(), audience: 'All' });
    setAnnouncements((prev) => [created, ...prev]);
    setTitle('');
    setContent('');
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Notifications' }]} />
      <section className="card stack-md">
        <div className="card-header">
          <h2>Inbox ({unreadCount} unread)</h2>
          {unreadCount > 0 && <Button size="sm" variant="secondary" onClick={() => void markAllRead()}><CheckCheck size={14} /><span>Mark All Read</span></Button>}
        </div>
        {items.length === 0 ? (
          <EmptyState icon={<Bell size={26} />} title="All caught up" description="Approval, leave, payroll, and system notifications will appear here." />
        ) : (
          <div className="compact-list">
            {items.map((n) => (
              <div key={n.id} className="compact-row" style={{ opacity: n.isRead ? 0.65 : 1 }}>
                <div><div className="row-title">{n.title}</div><div className="muted-text" style={{ fontSize: 12 }}>{n.message} · {new Date(n.createdAtUtc).toLocaleString()}</div></div>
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
            <label className="form-full"><span>Title *</span><input required value={title} onChange={(e) => setTitle(e.target.value)} /></label>
            <label className="form-full"><span>Message *</span><input required value={content} onChange={(e) => setContent(e.target.value)} /></label>
            <div className="form-actions"><Button type="submit">Publish Announcement</Button></div>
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

