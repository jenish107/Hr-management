import { ChevronRight } from 'lucide-react';
import { Link } from 'react-router-dom';

export interface BreadcrumbItem {
  label: string;
  to?: string;
}

interface BreadcrumbsProps {
  items: BreadcrumbItem[];
}

export function Breadcrumbs({ items }: BreadcrumbsProps) {
  return (
    <nav aria-label="Breadcrumb" style={{ display: 'flex', alignItems: 'center', gap: 6, fontSize: 12, color: 'var(--text-muted)' }}>
      {items.map((item, idx) => {
        const isLast = idx === items.length - 1;
        return (
          <span key={`${item.label}-${idx}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
            {idx > 0 && <ChevronRight size={12} />}
            {item.to && !isLast ? (
              <Link to={item.to} style={{ color: 'var(--text-muted)', textDecoration: 'none' }}>
                {item.label}
              </Link>
            ) : (
              <span style={{ color: isLast ? 'var(--text)' : 'var(--text-muted)', fontWeight: isLast ? 600 : 400 }}>
                {item.label}
              </span>
            )}
          </span>
        );
      })}
    </nav>
  );
}

