import { Spinner } from '../Loading';
import styles from './ToggleSwitch.module.css';

export interface ToggleSwitchProps {
  checked: boolean;
  onChange: (nextChecked: boolean) => void;
  label?: string;
  description?: string;
  ariaLabel?: string;
  disabled?: boolean;
  loading?: boolean;
  size?: 'sm' | 'md';
  showStateText?: boolean;
  id?: string;
}

export function ToggleSwitch({
  checked,
  onChange,
  label,
  description,
  ariaLabel,
  disabled = false,
  loading = false,
  size = 'md',
  showStateText = false,
  id,
}: ToggleSwitchProps) {
  const isDisabled = disabled || loading;

  const handleToggle = () => {
    if (isDisabled) return;
    onChange(!checked);
  };

  return (
    <div
      className={`${styles.wrap} ${isDisabled ? styles.wrapDisabled : ''}`}
      onClick={label || description ? handleToggle : undefined}
    >
      <button
        id={id}
        type="button"
        role="switch"
        aria-checked={checked}
        aria-busy={loading || undefined}
        aria-label={ariaLabel ?? label ?? 'Toggle setting'}
        disabled={isDisabled}
        className={[
          styles.track,
          size === 'sm' ? styles.trackSm : '',
          checked ? styles.trackChecked : '',
        ]
          .filter(Boolean)
          .join(' ')}
        onClick={(e) => {
          e.stopPropagation();
          handleToggle();
        }}
      >
        <span className={styles.thumb}>
          {loading && (
            <Spinner
              size="xs"
              color={checked ? 'var(--primary)' : 'var(--text-muted)'}
              label="Updating"
            />
          )}
        </span>
      </button>

      {showStateText && (
        <span className={`${styles.stateText} ${checked ? styles.stateTextOn : ''}`}>
          {checked ? 'ON' : 'OFF'}
        </span>
      )}

      {(label || description) && (
        <div className={styles.labelGroup}>
          {label && <span className={styles.label}>{label}</span>}
          {description && <span className={styles.description}>{description}</span>}
        </div>
      )}
    </div>
  );
}

