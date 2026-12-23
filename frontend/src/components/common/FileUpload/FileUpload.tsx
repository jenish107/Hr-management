import {
  File as FileIcon,
  FileImage,
  FileSpreadsheet,
  FileText,
  RefreshCw,
  UploadCloud,
  X,
} from 'lucide-react';
import {
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type ChangeEvent,
  type DragEvent,
  type KeyboardEvent,
} from 'react';
import styles from './FileUpload.module.css';

export interface FileUploadProps {
  value: File | null;
  onChange: (file: File | null) => void;
  accept?: string;
  maxSizeBytes?: number;
  disabled?: boolean;
  required?: boolean;
  hint?: string;
  error?: string | null;
  onError?: (message: string | null) => void;
  id?: string;
  className?: string;
}

const DEFAULT_MAX_SIZE_BYTES = 10 * 1024 * 1024; // 10 MB

function formatFileSize(bytes: number): string {
  if (bytes < 1024) return `${bytes} B`;
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
  return `${(bytes / (1024 * 1024)).toFixed(2)} MB`;
}

function getFileExtension(name: string): string {
  const idx = name.lastIndexOf('.');
  return idx >= 0 ? name.slice(idx).toLowerCase() : '';
}

function parseAcceptedExtensions(accept?: string): string[] {
  if (!accept) return [];
  return accept
    .split(',')
    .map((item) => item.trim().toLowerCase())
    .filter(Boolean);
}

function isFileTypeAllowed(file: File, allowed: string[]): boolean {
  if (allowed.length === 0) return true;
  const ext = getFileExtension(file.name);
  const mime = file.type.toLowerCase();
  return allowed.some((rule) => {
    if (rule.startsWith('.')) return ext === rule;
    if (rule.endsWith('/*')) return mime.startsWith(rule.slice(0, -1));
    return mime === rule;
  });
}

function renderFileBadge(file: File) {
  const ext = getFileExtension(file.name).replace('.', '');
  if (['png', 'jpg', 'jpeg', 'webp', 'gif'].includes(ext) || file.type.startsWith('image/')) {
    return { icon: <FileImage size={20} />, tone: 'image', label: ext.toUpperCase() || 'IMG' };
  }
  if (['csv', 'xlsx', 'xls'].includes(ext)) {
    return { icon: <FileSpreadsheet size={20} />, tone: 'sheet', label: ext.toUpperCase() };
  }
  if (['pdf', 'doc', 'docx', 'txt'].includes(ext)) {
    return { icon: <FileText size={20} />, tone: 'doc', label: ext.toUpperCase() };
  }
  return { icon: <FileIcon size={20} />, tone: 'default', label: ext ? ext.toUpperCase() : 'FILE' };
}

export function FileUpload({
  value,
  onChange,
  accept,
  maxSizeBytes = DEFAULT_MAX_SIZE_BYTES,
  disabled = false,
  required = false,
  hint,
  error,
  onError,
  id,
  className = '',
}: FileUploadProps) {
  const generatedId = useId();
  const inputId = id ?? generatedId;
  const inputRef = useRef<HTMLInputElement>(null);
  const dragDepthRef = useRef(0);

  const [isDragging, setIsDragging] = useState(false);
  const [localError, setLocalError] = useState<string | null>(null);

  const acceptedRules = useMemo(() => parseAcceptedExtensions(accept), [accept]);
  const displayError = error ?? localError;

  const isImage = useMemo(() => {
    if (!value) return false;
    const ext = getFileExtension(value.name);
    return value.type.startsWith('image/') || ['.png', '.jpg', '.jpeg', '.webp', '.gif'].includes(ext);
  }, [value]);

  const previewUrl = useMemo(() => {
    if (!value || !isImage) return null;
    return URL.createObjectURL(value);
  }, [value, isImage]);

  useEffect(() => {
    return () => {
      if (previewUrl) URL.revokeObjectURL(previewUrl);
    };
  }, [previewUrl]);

  const reportError = (msg: string | null) => {
    setLocalError(msg);
    onError?.(msg);
  };

  const openPicker = () => {
    if (disabled) return;
    inputRef.current?.click();
  };

  const validateAndSelect = (file: File | null) => {
    if (!file) return;

    if (file.size === 0) {
      reportError('The selected file is empty.');
      return;
    }

    if (maxSizeBytes > 0 && file.size > maxSizeBytes) {
      reportError(`File exceeds maximum size limit (${formatFileSize(maxSizeBytes)}).`);
      return;
    }

    if (!isFileTypeAllowed(file, acceptedRules)) {
      const formatted = acceptedRules
        .map((r) => (r.startsWith('.') ? r.slice(1).toUpperCase() : r))
        .join(', ');
      reportError(`File type not supported. Permitted: ${formatted}.`);
      return;
    }

    reportError(null);
    onChange(file);
  };

  const handleInputChange = (e: ChangeEvent<HTMLInputElement>) => {
    const selected = e.target.files?.[0] ?? null;
    validateAndSelect(selected);
    // Reset so selecting the exact same file again still triggers onChange
    e.target.value = '';
  };

  const handleClear = () => {
    if (disabled) return;
    reportError(null);
    onChange(null);
    if (inputRef.current) inputRef.current.value = '';
  };

  const handleDragEnter = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    if (disabled) return;
    dragDepthRef.current += 1;
    setIsDragging(true);
  };

  const handleDragOver = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    if (disabled) return;
    e.dataTransfer.dropEffect = 'copy';
  };

  const handleDragLeave = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    if (disabled) return;
    dragDepthRef.current = Math.max(0, dragDepthRef.current - 1);
    if (dragDepthRef.current === 0) {
      setIsDragging(false);
    }
  };

  const handleDrop = (e: DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    e.stopPropagation();
    dragDepthRef.current = 0;
    setIsDragging(false);
    if (disabled) return;
    const dropped = e.dataTransfer.files?.[0] ?? null;
    validateAndSelect(dropped);
  };

  const handleKeyDown = (e: KeyboardEvent<HTMLDivElement>) => {
    if (disabled) return;
    if (e.key === 'Enter' || e.key === ' ') {
      e.preventDefault();
      openPicker();
    }
  };

  const fileBadge = value ? renderFileBadge(value) : null;
  const acceptedChips = useMemo(
    () =>
      acceptedRules
        .filter((rule) => rule.startsWith('.'))
        .map((rule) => rule.slice(1).toUpperCase()),
    [acceptedRules],
  );

  return (
    <div className={`${styles.root} ${className}`}>
      <input
        ref={inputRef}
        id={inputId}
        type="file"
        accept={accept}
        required={required && !value}
        disabled={disabled}
        className={styles.hiddenInput}
        onChange={handleInputChange}
        tabIndex={-1}
        aria-hidden="true"
      />

      {!value ? (
        <div
          role="button"
          tabIndex={disabled ? -1 : 0}
          aria-disabled={disabled}
          aria-invalid={Boolean(displayError)}
          className={[
            styles.dropzone,
            isDragging ? styles.dropzoneDragging : '',
            displayError ? styles.dropzoneError : '',
            disabled ? styles.dropzoneDisabled : '',
          ]
            .filter(Boolean)
            .join(' ')}
          onClick={openPicker}
          onKeyDown={handleKeyDown}
          onDragEnter={handleDragEnter}
          onDragOver={handleDragOver}
          onDragLeave={handleDragLeave}
          onDrop={handleDrop}
        >
          <div className={`${styles.iconCircle} ${isDragging ? styles.iconCircleActive : ''}`}>
            <UploadCloud size={22} />
          </div>

          <div className={styles.dropContent}>
            <p className={styles.dropTitle}>
              {isDragging ? (
                'Drop your file to attach'
              ) : (
                <>
                  <span className={styles.browseText}>Click to browse</span> or drag and drop
                </>
              )}
            </p>
            <p className={styles.dropHint}>
              {hint ?? `Maximum file size: ${formatFileSize(maxSizeBytes)}`}
            </p>
          </div>

          {acceptedChips.length > 0 && (
            <div className={styles.formatList} aria-label="Supported file formats">
              {acceptedChips.map((chip) => (
                <span key={chip} className={styles.formatChip}>
                  {chip}
                </span>
              ))}
            </div>
          )}
        </div>
      ) : (
        <div
          className={[
            styles.previewCard,
            isDragging ? styles.dropzoneDragging : '',
            displayError ? styles.dropzoneError : '',
          ]
            .filter(Boolean)
            .join(' ')}
          onDragEnter={handleDragEnter}
          onDragOver={handleDragOver}
          onDragLeave={handleDragLeave}
          onDrop={handleDrop}
        >
          {previewUrl ? (
            <div className={styles.thumbWrap}>
              <img src={previewUrl} alt={value.name} className={styles.thumbImg} />
            </div>
          ) : (
            <div
              className={`${styles.fileIconBox} ${
                fileBadge ? styles[`tone_${fileBadge.tone}`] : ''
              }`}
            >
              {fileBadge?.icon}
            </div>
          )}

          <div className={styles.fileMeta}>
            <p className={styles.fileName} title={value.name}>
              {value.name}
            </p>
            <div className={styles.fileDetails}>
              {fileBadge && <span className={styles.extTag}>{fileBadge.label}</span>}
              <span className={styles.fileSize}>{formatFileSize(value.size)}</span>
              <span className={styles.dot} aria-hidden="true">
                ·
              </span>
              <span className={styles.readyText}>Ready to upload</span>
            </div>
          </div>

          <div className={styles.fileActions}>
            <button
              type="button"
              className={styles.actionBtn}
              onClick={openPicker}
              disabled={disabled}
              title="Replace file"
              aria-label="Replace file"
            >
              <RefreshCw size={14} />
              <span>Replace</span>
            </button>
            <button
              type="button"
              className={`${styles.actionBtn} ${styles.removeBtn}`}
              onClick={handleClear}
              disabled={disabled}
              title="Remove file"
              aria-label="Remove file"
            >
              <X size={15} />
            </button>
          </div>
        </div>
      )}

      {displayError && (
        <p className={styles.errorText} role="alert">
          {displayError}
        </p>
      )}
    </div>
  );
}

