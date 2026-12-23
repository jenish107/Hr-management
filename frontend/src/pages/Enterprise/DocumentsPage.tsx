import { Download, FileText, Upload } from 'lucide-react';
import { useEffect, useState, type SubmitEvent } from 'react';
import { Breadcrumbs } from '../../components/common/Breadcrumbs';
import { Button } from '../../components/common/Button';
import { EmptyState } from '../../components/common/EmptyState';
import { FileUpload } from '../../components/common/FileUpload';
import { StatusBadge } from '../../components/common/StatusBadge';
import { env } from '../../config/env';
import { api, getStoredToken } from '../../services/api';

interface DocItem { id: number; title: string; category: string; originalFileName: string; sizeBytes: number; isVerified: boolean; uploadedAtUtc: string; }

const ACCEPTED_DOCUMENT_TYPES = '.pdf,.doc,.docx,.png,.jpg,.jpeg,.txt,.csv,.xlsx';
const MAX_DOCUMENT_SIZE_BYTES = 10 * 1024 * 1024; // 10 MB

export function DocumentsPage() {
  const [docs, setDocs] = useState<DocItem[]>([]);
  const [title, setTitle] = useState('');
  const [category, setCategory] = useState('Policy');
  const [file, setFile] = useState<File | null>(null);
  const [fileError, setFileError] = useState<string | null>(null);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let active = true;
    api.get<DocItem[]>('/api/documents').then((d) => { if (active) setDocs(d); }).catch(() => {});
    return () => { active = false; };
  }, []);

  const handleUpload = async (e: SubmitEvent<HTMLFormElement>) => {
    e.preventDefault();
    if (!file) {
      setFileError('Please choose a file to upload.');
      return;
    }
    setError(null);
    setFileError(null);
    setUploading(true);
    try {
      const form = new FormData();
      form.append('file', file);
      form.append('title', title.trim());
      form.append('category', category);
      const token = getStoredToken();
      const res = await fetch(`${env.apiBaseUrl}/api/documents/upload`, {
        method: 'POST',
        headers: token ? { Authorization: `Bearer ${token}` } : {},
        body: form,
      });
      if (!res.ok) {
        const payload = (await res.json().catch(() => ({}))) as { message?: string };
        setError(payload.message ?? 'Upload failed.');
        return;
      }
      const created = (await res.json()) as DocItem;
      setDocs((prev) => [created, ...prev]);
      setTitle('');
      setFile(null);
    } finally {
      setUploading(false);
    }
  };

  const handleDownload = async (doc: DocItem) => {
    const token = getStoredToken();
    const res = await fetch(`${env.apiBaseUrl}/api/documents/${doc.id}/download`, {
      headers: token ? { Authorization: `Bearer ${token}` } : {},
    });
    if (!res.ok) { setError('Unable to download document.'); return; }
    const blob = await res.blob();
    const url = window.URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = doc.originalFileName;
    document.body.appendChild(a);
    a.click();
    a.remove();
    window.URL.revokeObjectURL(url);
  };

  return (
    <div className="stack-lg">
      <Breadcrumbs items={[{ label: 'Dashboard', to: '/dashboard' }, { label: 'Documents' }]} />
      {error && <div className="state-box state-box--error">{error}</div>}
      <section className="card stack-md">
        <h2>Upload Document</h2>
        <form className="form-grid" onSubmit={handleUpload}>
          <label><span>Title</span><input value={title} onChange={(e) => setTitle(e.target.value)} placeholder="e.g. Employee Handbook" /></label>
          <label><span>Category</span><input value={category} onChange={(e) => setCategory(e.target.value)} /></label>
          <div className="form-full">
            <span className="field-label" style={{ display: 'block', marginBottom: 6, fontSize: 13, fontWeight: 600, color: 'var(--text-secondary)' }}>
              File *
            </span>
            <FileUpload
              value={file}
              onChange={(nextFile) => {
                setFile(nextFile);
                if (nextFile) setFileError(null);
              }}
              accept={ACCEPTED_DOCUMENT_TYPES}
              maxSizeBytes={MAX_DOCUMENT_SIZE_BYTES}
              hint="Supported HR documents and images · max 10 MB"
              error={fileError}
              onError={setFileError}
              disabled={uploading}
              required
            />
          </div>
          <div className="form-actions">
            <Button type="submit" disabled={uploading || !file}>
              <Upload size={14} />
              <span>{uploading ? 'Uploading...' : 'Upload Securely'}</span>
            </Button>
          </div>
        </form>
      </section>
      <section className="card">
        <div className="card-header"><h2>Documents ({docs.length})</h2></div>
        {docs.length === 0 ? (
          <EmptyState icon={<FileText size={26} />} title="No documents uploaded" description="Contracts, IDs, policies, and certificates are stored securely here." />
        ) : (
          <div className="table-wrap"><table className="data-table"><thead><tr><th>Title</th><th>Category</th><th>File</th><th>Size</th><th>Verified</th><th className="text-right">Action</th></tr></thead><tbody>
            {docs.map((d) => (
              <tr key={d.id}>
                <td className="row-title">{d.title}</td><td><code>{d.category}</code></td><td className="muted-text">{d.originalFileName}</td>
                <td>{(d.sizeBytes / 1024).toFixed(1)} KB</td><td><StatusBadge status={d.isVerified ? 'Approved' : 'Pending'} /></td>
                <td className="text-right"><Button size="sm" variant="secondary" onClick={() => void handleDownload(d)}><Download size={14} /><span>Download</span></Button></td>
              </tr>
            ))}
          </tbody></table></div>
        )}
      </section>
    </div>
  );
}

