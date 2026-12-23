import { Bell, X } from 'lucide-react';
import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useNotifications } from '../hooks/useNotifications';
import { NotificationDropdown } from './NotificationDropdown';

export function NotificationBell() {
  const [open, setOpen] = useState(false);
  const wrapperRef = useRef<HTMLDivElement | null>(null);
  const navigate = useNavigate();
  const {
    items,
    unreadCount,
    liveToast,
    dismissToast,
    markRead,
    markAllRead,
    deleteNotification,
  } = useNotifications();

  useEffect(() => {
    if (!open) return;
    const onClickOutside = (event: MouseEvent) => {
      if (wrapperRef.current && !wrapperRef.current.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    const onEscape = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    document.addEventListener('mousedown', onClickOutside);
    document.addEventListener('keydown', onEscape);
    return () => {
      document.removeEventListener('mousedown', onClickOutside);
      document.removeEventListener('keydown', onEscape);
    };
  }, [open]);

  return (
    <div ref={wrapperRef} style={{ position: 'relative' }}>
      <button
        type="button"
        className="icon-btn topbar-icon-link"
        title="Notifications"
        aria-label={`Notifications (${unreadCount} unread)`}
        aria-expanded={open}
        onClick={() => setOpen((prev) => !prev)}
        style={{ position: 'relative' }}
      >
        <Bell size={16} aria-hidden="true" />
        {unreadCount > 0 && (
          <span
            aria-hidden="true"
            style={{
              position: 'absolute',
              top: '-4px',
              right: '-4px',
              minWidth: '17px',
              height: '17px',
              padding: '0 4px',
              borderRadius: '999px',
              fontSize: '0.68rem',
              fontWeight: 700,
              display: 'inline-flex',
              alignItems: 'center',
              justifyContent: 'center',
              background: '#dc2626',
              color: '#ffffff',
            }}
          >
            {unreadCount > 99 ? '99+' : unreadCount}
          </span>
        )}
      </button>

      {open && (
        <NotificationDropdown
          items={items}
          unreadCount={unreadCount}
          onClose={() => setOpen(false)}
          onMarkRead={markRead}
          onMarkAllRead={markAllRead}
          onDelete={deleteNotification}
        />
      )}

      {liveToast && (
        <div
          role="status"
          aria-live="polite"
          style={{
            position: 'fixed',
            bottom: '1.25rem',
            right: '1.25rem',
            maxWidth: '340px',
            padding: '0.85rem 1rem',
            borderRadius: '10px',
            background: 'var(--bg-surface, #1e293b)',
            border: '1px solid var(--border-subtle, rgba(148,163,184,0.25))',
            boxShadow: '0 12px 32px rgba(0,0,0,0.3)',
            zIndex: 100,
            display: 'flex',
            alignItems: 'flex-start',
            gap: '0.75rem',
          }}
        >
          <button
            type="button"
            onClick={() => {
              markRead(liveToast.id);
              dismissToast();
              if (liveToast.linkUrl) void navigate(liveToast.linkUrl);
            }}
            style={{
              flex: 1,
              textAlign: 'left',
              background: 'transparent',
              border: 'none',
              padding: 0,
              color: 'inherit',
              cursor: 'pointer',
            }}
          >
            <div style={{ fontWeight: 700, fontSize: '0.85rem' }}>{liveToast.title}</div>
            <div style={{ fontSize: '0.78rem', opacity: 0.82, marginTop: '0.2rem' }}>
              {liveToast.message}
            </div>
          </button>
          <button
            type="button"
            className="icon-btn"
            aria-label="Dismiss notification"
            onClick={dismissToast}
          >
            <X size={14} aria-hidden="true" />
          </button>
        </div>
      )}
    </div>
  );
}

