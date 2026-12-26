import {
  useCallback,
  useEffect,
  useLayoutEffect,
  useRef,
  useState,
  type KeyboardEvent,
  type ReactNode,
} from 'react';
import styles from './Tabs.module.css';

export interface TabItem<T extends string = string> {
  value: T;
  label: string;
  icon?: ReactNode;
  badge?: number | string;
  disabled?: boolean;
}

export interface TabsProps<T extends string = string> {
  items: TabItem<T>[];
  value: T;
  onChange: (nextValue: T) => void;
  ariaLabel: string;
  className?: string;
}

export function Tabs<T extends string = string>({
  items,
  value,
  onChange,
  ariaLabel,
  className = '',
}: TabsProps<T>) {
  const listRef = useRef<HTMLDivElement>(null);
  const tabRefs = useRef<Map<string, HTMLButtonElement>>(new Map());
  const [indicator, setIndicator] = useState<{ left: number; width: number; ready: boolean }>({
    left: 0,
    width: 0,
    ready: false,
  });

  const updateIndicator = useCallback(() => {
    const activeBtn = tabRefs.current.get(value);
    const listEl = listRef.current;
    if (!activeBtn || !listEl) return;

    setIndicator({
      left: activeBtn.offsetLeft,
      width: activeBtn.offsetWidth,
      ready: true,
    });
  }, [value]);

  useLayoutEffect(() => {
    updateIndicator();
    const activeBtn = tabRefs.current.get(value);
    if (activeBtn && listRef.current) {
      activeBtn.scrollIntoView({ behavior: 'smooth', block: 'nearest', inline: 'nearest' });
    }
  }, [updateIndicator, value, items.length]);

  useEffect(() => {
    const listEl = listRef.current;
    if (!listEl) return;
    const ro = new ResizeObserver(() => updateIndicator());
    ro.observe(listEl);
    window.addEventListener('resize', updateIndicator);
    return () => {
      ro.disconnect();
      window.removeEventListener('resize', updateIndicator);
    };
  }, [updateIndicator]);

  const handleKeyDown = (e: KeyboardEvent<HTMLButtonElement>, index: number) => {
    const enabledIndices = items
      .map((item, idx) => (item.disabled ? -1 : idx))
      .filter((idx) => idx !== -1);
    if (enabledIndices.length === 0) return;

    const currentPos = enabledIndices.indexOf(index);
    let targetIdx: number | null = null;

    if (e.key === 'ArrowRight') {
      targetIdx = enabledIndices[(currentPos + 1) % enabledIndices.length];
    } else if (e.key === 'ArrowLeft') {
      targetIdx = enabledIndices[(currentPos - 1 + enabledIndices.length) % enabledIndices.length];
    } else if (e.key === 'Home') {
      targetIdx = enabledIndices[0];
    } else if (e.key === 'End') {
      targetIdx = enabledIndices[enabledIndices.length - 1];
    }

    if (targetIdx !== null) {
      e.preventDefault();
      e.stopPropagation();
      const targetItem = items[targetIdx];
      onChange(targetItem.value);
      tabRefs.current.get(targetItem.value)?.focus();
    }
  };

  return (
    <div
      ref={listRef}
      role="tablist"
      aria-label={ariaLabel}
      className={`${styles.tabList} ${className}`}
    >
      {indicator.ready && (
        <span
          aria-hidden="true"
          className={styles.indicator}
          style={{
            width: indicator.width,
            transform: `translate3d(${indicator.left}px, 0, 0)`,
          }}
        />
      )}

      {items.map((item, index) => {
        const isActive = item.value === value;
        return (
          <button
            key={item.value}
            ref={(el) => {
              if (el) tabRefs.current.set(item.value, el);
              else tabRefs.current.delete(item.value);
            }}
            type="button"
            role="tab"
            aria-selected={isActive}
            tabIndex={isActive ? 0 : -1}
            disabled={item.disabled}
            className={[
              styles.tab,
              isActive ? styles.tabActive : '',
              item.disabled ? styles.tabDisabled : '',
            ]
              .filter(Boolean)
              .join(' ')}
            onClick={(e) => {
              e.stopPropagation();
              if (!item.disabled && item.value !== value) {
                onChange(item.value);
              }
            }}
            onKeyDown={(e) => handleKeyDown(e, index)}
          >
            {item.icon}
            <span>{item.label}</span>
            {item.badge !== undefined && <span>({item.badge})</span>}
          </button>
        );
      })}
    </div>
  );
}

export interface TabPanelProps {
  children: ReactNode;
  className?: string;
}

export function TabPanel({ children, className = '' }: TabPanelProps) {
  return (
    <div role="tabpanel" className={`${styles.tabPanel} ${className}`}>
      {children}
    </div>
  );
}

