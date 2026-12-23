import { CheckCheck, Trash2 } from 'lucide-react';
import { Link, useNavigate } from 'react-router-dom';
import type { NotificationItem } from '../services/notificationService';

interface NotificationDropdownProps {
  items: NotificationItem[];
  unreadCount: number;
  onClose: () => void;
  onMarkRead: (id: number) => void;
  onMarkAllRead: () => void;
  onDelete: (id: number) => void;
}

export function NotificationDropdown({
  items,
  unreadCount,
  onClose,
  onMarkRead,
  onMarkAllRead,
  onDelete,
}: NotificationDropdownProps) {
  const navigate = useNavigate();

  const handleOpen = (item: NotificationItem) => {
    if (!item.isRead) onMarkRead(item.id);
    onClose();
    if (item.linkUrl) {
      void navigate(item.linkUrl);
    }
  };

  return (
    <div
      role="menu"
      aria-label="Recent notifications"
      style={{
        position: 'absolute',
        right: 0,
        top: 'calc(100% + 8px)',
        width: 'min(360px, 90vw)',
        maxHeight: '440px',
        display: 'flex',
        flexDirection: 'column',
        background: 'var(--bg-surface, #1e293b)',
        border: '1px solid var(--border-subtle, rgba(148,163,184,0.2))',
        borderRadius: '12px',
        boxShadow: '0 16px 40px rgba(0,0,0,0.28)',
        zIndex: 50,
        overflow: 'hidden',
      }}
    >
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          padding: '0.75rem 1rem',
          borderBottom: '1px solid var(--border-subtle, rgba(148,163,184,0.16))',
        }}
      >
        <strong>Notifications {unreadCount > 0 ? `(${unreadCount})` : ''}</strong>
        {unreadCount > 0 && (
          <button
            type="button"
            className="quick-link-chip"
            onClick={onMarkAllRead}
            style={{ fontSize: '0.75rem' }}
          >
            <CheckCheck size={13} aria-hidden="true" />
            <span>Mark all read</span>
          </button>
        )}
      </div>

      <div style={{ overflowY: 'auto', flex: 1 }}>
        {items.length === 0 ? (
          <div style={{ padding: '1.5rem 1rem', textAlign: 'center', opacity: 0.7 }}>
            You are all caught up.
          </div>
        ) : (
          items.slice(0, 8).map((item) => (
            <div
              key={item.id}
              style={{
                display: 'flex',
                alignItems: 'flex-start',
                gap: '0.5rem',
                padding: '0.75rem 1rem',
                borderBottom: '1px solid var(--border-subtle, rgba(148,163,184,0.1))',
                background: item.isRead ? 'transparent' : 'rgba(99, 102, 241, 0.08)',
              }}
            >
              <button
                type="button"
                onClick={() => handleOpen(item)}
                style={{
                  flex: 1,
                  textAlign: 'left',
                  background: 'transparent',
                  border: 'none',
                  padding: 0,
                  cursor: 'pointer',
                  color: 'inherit',
                }}
              >
                <div style={{ fontSize: '0.85rem', fontWeight: item.isRead ? 500 : 700 }}>
                  {item.title}
                </div>
                <div style={{ fontSize: '0.78rem', opacity: 0.78, marginTop: '0.15rem' }}>
                  {item.message}
                </div>
                <div style={{ fontSize: '0.7rem', opacity: 0.55, marginTop: '0.2rem' }}>
                  {item.module || item.category} ·{' '}
                  {new Date(item.createdAtUtc).toLocaleString()}
                </div>
              </button>
              <button
                type="button"
                className="icon-btn"
                aria-label={`Delete notification ${item.title}`}
                onClick={() => onDelete(item.id)}
              >
                <Trash2 size={13} aria-hidden="true" />
              </button>
            </div>
          ))
        )}
      </div>

      <div
        style={{
          padding: '0.6rem 1rem',
          borderTop: '1px solid var(--border-subtle, rgba(148,163,184,0.16))',
          textAlign: 'center',
        }}
      >
        <Link to="/notifications" onClick={onClose} style={{ fontSize: '0.8rem' }}>
          View all notifications
        </Link>
      </div>
    </div>
  );
}

