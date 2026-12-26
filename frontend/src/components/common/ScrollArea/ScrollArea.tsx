import type { CSSProperties, ReactNode } from 'react';

export interface ScrollAreaProps {
  children: ReactNode;
  maxHeight?: number | string;
  className?: string;
  style?: CSSProperties;
  ariaLabel?: string;
}

export function ScrollArea({
  children,
  maxHeight,
  className = '',
  style,
  ariaLabel,
}: ScrollAreaProps) {
  return (
    <div
      className={`scroll-area ${className}`}
      style={{ maxHeight, ...style }}
      aria-label={ariaLabel}
    >
      {children}
    </div>
  );
}

