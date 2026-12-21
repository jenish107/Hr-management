import { Calendar, ChevronLeft, ChevronRight } from 'lucide-react';
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
} from 'react';
import { createPortal } from 'react-dom';
import { getTodayIsoDate } from '../../../utils/formatDate';
import styles from './DatePicker.module.css';

export interface DateRange {
  start: string;
  end: string;
}

interface BaseDatePickerProps {
  placeholder?: string;
  ariaLabel?: string;
  clearable?: boolean;
  minDate?: string;
  disabled?: boolean;
  className?: string;
}

export interface SingleDatePickerProps extends BaseDatePickerProps {
  mode?: 'single';
  value: string;
  onChange: (isoDate: string) => void;
}

export interface RangeDatePickerProps extends BaseDatePickerProps {
  mode: 'range';
  value: DateRange;
  onChange: (range: DateRange) => void;
}

export type DatePickerProps = SingleDatePickerProps | RangeDatePickerProps;

interface PopoverPosition {
  top: number;
  left: number;
}

const WEEKDAYS = ['Su', 'Mo', 'Tu', 'We', 'Th', 'Fr', 'Sa'] as const;
const MONTH_FORMATTER = new Intl.DateTimeFormat('en-US', {
  month: 'long',
  year: 'numeric',
});
const DISPLAY_FORMATTER = new Intl.DateTimeFormat('en-US', {
  month: 'short',
  day: 'numeric',
  year: 'numeric',
});

function parseIsoDate(iso: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(iso)) return null;
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
}

function toIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function formatSingle(iso: string): string {
  const parsed = parseIsoDate(iso);
  return parsed ? DISPLAY_FORMATTER.format(parsed) : '';
}

export function DatePicker(props: DatePickerProps) {
  const {
    placeholder,
    ariaLabel,
    clearable = false,
    minDate,
    disabled = false,
    className = '',
  } = props;

  const isRangeMode = props.mode === 'range';

  const initialAnchor = isRangeMode ? props.value.start : props.value;

  const [open, setOpen] = useState(false);
  const [draftStart, setDraftStart] = useState<string | null>(null);
  const [hoveredIso, setHoveredIso] = useState<string | null>(null);
  const [viewMonth, setViewMonth] = useState<Date>(() => {
    const parsed = parseIsoDate(initialAnchor);
    const base = parsed ?? new Date();
    return new Date(base.getFullYear(), base.getMonth(), 1);
  });
  const [popoverPos, setPopoverPos] = useState<PopoverPosition>({ top: 0, left: 0 });
  const [todayIso] = useState<string>(() => getTodayIsoDate());

  const triggerRef = useRef<HTMLButtonElement>(null);
  const popoverRef = useRef<HTMLDivElement>(null);

  const displayValue = useMemo(() => {
    if (props.mode === 'range') {
      const startText = formatSingle(props.value.start);
      const endText = formatSingle(props.value.end);
      if (startText && endText) {
        return props.value.start === props.value.end
          ? startText
          : `${startText} – ${endText}`;
      }
      return startText || endText;
    }
    return formatSingle(props.value);
  }, [props.mode, props.value]);

  const activeRange = useMemo<DateRange>(() => {
    if (props.mode !== 'range') {
      return { start: props.value, end: props.value };
    }
    if (draftStart) {
      if (hoveredIso) {
        return hoveredIso < draftStart
          ? { start: hoveredIso, end: draftStart }
          : { start: draftStart, end: hoveredIso };
      }
      return { start: draftStart, end: draftStart };
    }
    return props.value;
  }, [props.mode, props.value, draftStart, hoveredIso]);

  const calendarDays = useMemo(() => {
    const year = viewMonth.getFullYear();
    const month = viewMonth.getMonth();
    const firstWeekday = new Date(year, month, 1).getDay();
    const gridStart = new Date(year, month, 1 - firstWeekday);

    return Array.from({ length: 42 }, (_, idx) => {
      const date = new Date(
        gridStart.getFullYear(),
        gridStart.getMonth(),
        gridStart.getDate() + idx,
      );
      return {
        date,
        iso: toIsoDate(date),
        dayNumber: date.getDate(),
        inCurrentMonth: date.getMonth() === month,
      };
    });
  }, [viewMonth]);

  const updatePosition = useCallback(() => {
    const trigger = triggerRef.current;
    if (!trigger) return;

    const rect = trigger.getBoundingClientRect();
    const popoverWidth = 296;
    const popoverHeight = 342;
    const spaceBelow = window.innerHeight - rect.bottom;
    const openUpward = spaceBelow < popoverHeight + 12 && rect.top > popoverHeight + 12;

    const left = Math.min(
      Math.max(12, rect.left),
      Math.max(12, window.innerWidth - popoverWidth - 12),
    );

    setPopoverPos({
      top: openUpward ? rect.top - popoverHeight - 6 : rect.bottom + 6,
      left,
    });
  }, []);

  const closePopover = useCallback(() => {
    setOpen(false);
    setDraftStart(null);
    setHoveredIso(null);
  }, []);

  const openPopover = () => {
    if (disabled) return;
    const anchor = props.mode === 'range' ? props.value.start : props.value;
    const parsed = parseIsoDate(anchor);
    const base = parsed ?? new Date();
    setViewMonth(new Date(base.getFullYear(), base.getMonth(), 1));
    setDraftStart(null);
    setHoveredIso(null);
    updatePosition();
    setOpen(true);
  };

  useEffect(() => {
    if (!open) return;

    const handlePointerDown = (event: MouseEvent) => {
      const target = event.target as Node;
      if (triggerRef.current?.contains(target) || popoverRef.current?.contains(target)) {
        return;
      }
      closePopover();
    };

    const handleKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'Escape') {
        closePopover();
        triggerRef.current?.focus();
      }
    };

    const handleReposition = () => updatePosition();

    document.addEventListener('mousedown', handlePointerDown);
    window.addEventListener('keydown', handleKeyDown);
    window.addEventListener('resize', handleReposition);
    window.addEventListener('scroll', handleReposition, true);

    return () => {
      document.removeEventListener('mousedown', handlePointerDown);
      window.removeEventListener('keydown', handleKeyDown);
      window.removeEventListener('resize', handleReposition);
      window.removeEventListener('scroll', handleReposition, true);
    };
  }, [open, closePopover, updatePosition]);

  const handleDayClick = (iso: string) => {
    if (props.mode === 'range') {
      if (!draftStart) {
        setDraftStart(iso);
        setHoveredIso(iso);
        return;
      }

      const nextRange: DateRange =
        iso < draftStart ? { start: iso, end: draftStart } : { start: draftStart, end: iso };
      props.onChange(nextRange);
      closePopover();
      triggerRef.current?.focus();
      return;
    }

    props.onChange(iso);
    closePopover();
    triggerRef.current?.focus();
  };

  const handleClear = () => {
    if (props.mode === 'range') {
      props.onChange({ start: '', end: '' });
    } else {
      props.onChange('');
    }
    closePopover();
    triggerRef.current?.focus();
  };

  const handleSelectToday = () => {
    if (props.mode === 'range') {
      props.onChange({ start: todayIso, end: todayIso });
    } else {
      props.onChange(todayIso);
    }
    closePopover();
    triggerRef.current?.focus();
  };

  const shiftMonth = (delta: number) => {
    setViewMonth((prev) => new Date(prev.getFullYear(), prev.getMonth() + delta, 1));
  };

  const resolvedPlaceholder =
    placeholder ?? (isRangeMode ? 'Select date range' : 'Select date');

  return (
    <div className={`${styles.wrapper} ${className}`.trim()}>
      <button
        ref={triggerRef}
        type="button"
        aria-haspopup="dialog"
        aria-expanded={open}
        aria-label={ariaLabel}
        disabled={disabled}
        className={`${styles.trigger} ${open ? styles.triggerOpen : ''}`}
        onClick={() => (open ? closePopover() : openPopover())}
      >
        <span className={`${styles.triggerText} ${!displayValue ? styles.placeholder : ''}`}>
          {displayValue || resolvedPlaceholder}
        </span>
        <Calendar size={15} className={styles.icon} />
      </button>

      {open &&
        createPortal(
          <div
            ref={popoverRef}
            role="dialog"
            aria-label={isRangeMode ? 'Choose date range' : 'Choose date'}
            className={styles.popover}
            style={{ top: `${popoverPos.top}px`, left: `${popoverPos.left}px` }}
            onMouseLeave={() => {
              if (draftStart) setHoveredIso(null);
            }}
          >
            <div className={styles.header}>
              <span className={styles.monthTitle}>{MONTH_FORMATTER.format(viewMonth)}</span>
              <div className={styles.navGroup}>
                <button
                  type="button"
                  className={styles.navBtn}
                  onClick={() => shiftMonth(-1)}
                  aria-label="Previous month"
                >
                  <ChevronLeft size={15} />
                </button>
                <button
                  type="button"
                  className={styles.navBtn}
                  onClick={() => shiftMonth(1)}
                  aria-label="Next month"
                >
                  <ChevronRight size={15} />
                </button>
              </div>
            </div>

            <div className={styles.weekdays}>
              {WEEKDAYS.map((day) => (
                <span key={day} className={styles.weekday}>
                  {day}
                </span>
              ))}
            </div>

            <div className={styles.daysGrid}>
              {calendarDays.map((day) => {
                const isBeforeMin = Boolean(minDate && day.iso < minDate);
                const isToday = day.iso === todayIso;

                const hasRange = Boolean(activeRange.start && activeRange.end);
                const isRangeStart = Boolean(isRangeMode && activeRange.start === day.iso);
                const isRangeEnd = Boolean(isRangeMode && activeRange.end === day.iso);
                const isInRange = Boolean(
                  isRangeMode &&
                    hasRange &&
                    day.iso > activeRange.start &&
                    day.iso < activeRange.end,
                );
                const isSelected = isRangeMode
                  ? isRangeStart || isRangeEnd
                  : day.iso === props.value;

                return (
                  <button
                    key={day.iso}
                    type="button"
                    disabled={isBeforeMin}
                    onMouseEnter={() => {
                      if (isRangeMode && draftStart) {
                        setHoveredIso(day.iso);
                      }
                    }}
                    onClick={() => handleDayClick(day.iso)}
                    className={[
                      styles.dayBtn,
                      !day.inCurrentMonth ? styles.dayOutside : '',
                      isToday && !isSelected ? styles.dayToday : '',
                      isInRange ? styles.dayInRange : '',
                      isRangeStart && hasRange ? styles.dayRangeStart : '',
                      isRangeEnd && hasRange ? styles.dayRangeEnd : '',
                      isSelected ? styles.daySelected : '',
                    ]
                      .filter(Boolean)
                      .join(' ')}
                    aria-pressed={isSelected}
                  >
                    {day.dayNumber}
                  </button>
                );
              })}
            </div>

            <div className={styles.footer}>
              <span className={styles.rangeHint}>
                {isRangeMode
                  ? draftStart
                    ? 'Select end date'
                    : 'Select start date'
                  : ''}
              </span>
              <div className={styles.footerActions}>
                {clearable && (
                  <button type="button" className={styles.footerBtn} onClick={handleClear}>
                    Clear
                  </button>
                )}
                <button
                  type="button"
                  className={styles.footerBtn}
                  disabled={Boolean(minDate && todayIso < minDate)}
                  onClick={handleSelectToday}
                >
                  Today
                </button>
              </div>
            </div>
          </div>,
          document.body,
        )}
    </div>
  );
}
