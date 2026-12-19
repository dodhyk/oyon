import { FormEvent, useEffect, useMemo, useState } from 'react';
import * as XLSX from 'xlsx';

interface ConnectionSummary {
  id: string;
  name: string;
  providerType: string;
  host: string;
  port: number;
  databaseName: string;
  username: string;
  keyVersion: string;
  createdAtUtc: string;
}

interface DiffRow {
  rowKey: string;
  column: string;
  sourceValue: string;
  targetValue: string;
  status: 'Modified' | 'Added' | 'Removed';
}

interface ComparisonResult {
  matchedCount: number;
  modifiedCount: number;
  addedCount: number;
  removedCount: number;
  differences: DiffRow[];
}

type NavTab = 'diffs' | 'connections';

const apiBase = import.meta.env.VITE_API_BASE_URL || '/api';

export default function App() {
  const [activeTab, setActiveTab] = useState<NavTab>('diffs');
  const [search, setSearch] = useState('');
  const [connections, setConnections] = useState<ConnectionSummary[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [showModal, setShowModal] = useState(false);
  const [saving, setSaving] = useState(false);

  // Checker state
  const [sourceConnId, setSourceConnId] = useState('file:csv');
  const [targetConnId, setTargetConnId] = useState('file:csv');
  const [sourceFile, setSourceFile] = useState<File | null>(null);
  const [targetFile, setTargetFile] = useState<File | null>(null);
  const [sourceSheets, setSourceSheets] = useState<string[]>(['Sheet1']);
  const [targetSheets, setTargetSheets] = useState<string[]>(['Sheet1']);
  const [sourceSheet, setSourceSheet] = useState('Sheet1');
  const [targetSheet, setTargetSheet] = useState('Sheet1');
  const [sourceQuery, setSourceQuery] = useState('SELECT id, plan_tier, email_verified, updated_at\nFROM public.users\nORDER BY id;');
  const [targetQuery, setTargetQuery] = useState('SELECT id, plan_tier, email_verified, updated_at\nFROM public.users\nORDER BY id;');
  const [checking, setChecking] = useState(false);
  const [diffResult, setDiffResult] = useState<ComparisonResult | null>(null);

  const [form, setForm] = useState({
    name: '',
    providerType: 'PostgreSQL',
    host: '',
    port: 5432,
    databaseName: '',
    username: '',
    password: '',
  });

  async function loadData() {
    try {
      const connRes = await fetch(`${apiBase}/connections`);
      if (connRes.ok) {
        setConnections(await connRes.json());
      }
      setError(null);
    } catch {
      setError('Unable to reach Oyon API.');
    }
  }

  useEffect(() => {
    void loadData();
  }, []);

  async function handleSubmit(e: FormEvent) {
    e.preventDefault();
    setSaving(true);
    setError(null);
    try {
      const res = await fetch(`${apiBase}/connections`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(form),
      });

      if (!res.ok) {
        setError('Failed to save connection.');
        return;
      }

      setForm({
        name: '',
        providerType: 'PostgreSQL',
        host: '',
        port: 5432,
        databaseName: '',
        username: '',
        password: '',
      });
      setShowModal(false);
      await loadData();
    } finally {
      setSaving(false);
    }
  }

  async function handleDelete(id: string) {
    const res = await fetch(`${apiBase}/connections/${id}`, { method: 'DELETE' });
    if (res.ok) {
      await loadData();
    }
  }

  async function handleFileSelected(
    file: File | null,
    fileType: string,
    setFile: (f: File | null) => void,
    setSheets: (sheets: string[]) => void,
    setSheet: (s: string) => void
  ) {
    setFile(file);
    if (file && fileType === 'excel') {
      const buffer = await file.arrayBuffer();
      const wb = XLSX.read(buffer, { type: 'array' });
      if (wb.SheetNames.length > 0) {
        setSheets(wb.SheetNames);
        setSheet(wb.SheetNames[0]);
      }
    }
  }

  async function parseExcelToDataset(file: File, sheetName: string) {
    const buffer = await file.arrayBuffer();
    const wb = XLSX.read(buffer, { type: 'array' });

    const targetSheetName = wb.SheetNames.includes(sheetName) ? sheetName : wb.SheetNames[0];
    const ws = wb.Sheets[targetSheetName];
    const matrix = XLSX.utils.sheet_to_json<string[]>(ws, { header: 1, defval: '' });

    if (matrix.length === 0) {
      return { columns: [] as string[], rows: [] as Record<string, string>[] };
    }

    const columns = matrix[0].map((c, idx) => (String(c).trim() || `column_${idx + 1}`));
    const rows = matrix.slice(1).map((r) => {
      const obj: Record<string, string> = {};
      columns.forEach((col, idx) => {
        obj[col] = r[idx] !== undefined && r[idx] !== null ? String(r[idx]) : '';
      });
      return obj;
    });

    return { columns, rows };
  }

  async function buildCompareSide(
    selectedId: string,
    file: File | null,
    sheet: string,
    query: string,
    sideName: string
  ) {
    if (selectedId.startsWith('file:')) {
      const fileType = selectedId.replace('file:', '');
      if (!file) {
        throw new Error(`Please upload a ${fileType.toUpperCase()} file for ${sideName}.`);
      }
      if (fileType === 'excel') {
        const dataset = await parseExcelToDataset(file, sheet);
        return { dataset };
      }
      const rawText = await file.text();
      return { rawText, format: fileType };
    }

    if (!query.trim()) {
      throw new Error(`Please enter a SQL query for ${sideName}.`);
    }
    return { connectionId: selectedId, sqlQuery: query };
  }

  async function handleRunCheck() {
    setChecking(true);
    setError(null);
    try {
      const [source, target] = await Promise.all([
        buildCompareSide(sourceConnId, sourceFile, sourceSheet, sourceQuery, 'Source'),
        buildCompareSide(targetConnId, targetFile, targetSheet, targetQuery, 'Target'),
      ]);

      const res = await fetch(`${apiBase}/comparison`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ source, target }),
      });

      if (!res.ok) {
        const problem = await res.json().catch(() => null);
        throw new Error(problem?.detail || 'Comparison failed.');
      }

      setDiffResult(await res.json());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Comparison failed.');
    } finally {
      setChecking(false);
    }
  }

  const filteredConnections = useMemo(() => {
    const q = search.trim().toLowerCase();
    if (!q) return connections;
    return connections.filter(
      (c) =>
        c.name.toLowerCase().includes(q) ||
        c.host.toLowerCase().includes(q) ||
        c.databaseName.toLowerCase().includes(q) ||
        c.providerType.toLowerCase().includes(q)
    );
  }, [connections, search]);

  const tabTitle: Record<NavTab, string> = {
    diffs: 'Data Diff Checker',
    connections: 'Database Connections',
  };

  function renderCheckerColumn(
    side: 'Source' | 'Target',
    selectedId: string,
    onSelectChange: (val: string) => void,
    file: File | null,
    setFile: (f: File | null) => void,
    sheets: string[],
    setSheets: (s: string[]) => void,
    sheet: string,
    onSheetChange: (s: string) => void,
    query: string,
    onQueryChange: (q: string) => void
  ) {
    const isFile = selectedId.startsWith('file:');
    const fileType = selectedId.replace('file:', '');
    const acceptMap: Record<string, string> = {
      csv: '.csv,text/csv',
      tsv: '.tsv,.txt,text/tab-separated-values',
      excel: '.xlsx,.xls,application/vnd.openxmlformats-officedocument.spreadsheetml.sheet,application/vnd.ms-excel',
    };

    return (
      <div className="checker-col">
        <select
          className="checker-select"
          aria-label={`Select ${side}`}
          value={selectedId}
          onChange={(e) => {
            onSelectChange(e.target.value);
            setFile(null);
            setSheets(['Sheet1']);
            onSheetChange('Sheet1');
          }}
        >
          <optgroup label="File Sources">
            <option value="file:csv">CSV</option>
            <option value="file:excel">EXCEL</option>
            <option value="file:tsv">TSV</option>
          </optgroup>
          {connections.length > 0 && (
            <optgroup label="Saved Database Connections">
              {connections.map((c) => (
                <option key={c.id} value={c.id}>
                  {c.name} ({c.providerType} • {c.host})
                </option>
              ))}
            </optgroup>
          )}
        </select>

        <div className="checker-box">
          <div className="checker-box-header">
            <span className="checker-label">
              {isFile ? `${side} File Upload` : `${side} SQL Query`}
            </span>
            <span className="badge-tag teal">
              {isFile ? fileType.toUpperCase() : 'DB'}
            </span>
          </div>

          {isFile ? (
            <>
              <label className="upload-dropzone">
                <input
                  type="file"
                  accept={acceptMap[fileType]}
                  onClick={(e) => {
                    (e.target as HTMLInputElement).value = '';
                  }}
                  onChange={(e) =>
                    void handleFileSelected(
                      e.target.files?.[0] ?? null,
                      fileType,
                      setFile,
                      setSheets,
                      onSheetChange
                    )
                  }
                />
                <span className="upload-title">
                  {file ? file.name : `Click to upload ${fileType.toUpperCase()} file`}
                </span>
                <span className="upload-sub">
                  {file
                    ? `${(file.size / 1024).toFixed(1)} KB • Ready to compare`
                    : `Accepted format: ${acceptMap[fileType].split(',')[0]}`}
                </span>
              </label>

              {fileType === 'excel' && (
                <div className="sheet-row">
                  <span className="checker-label">Sheet</span>
                  <select
                    className="sheet-select"
                    aria-label={`${side} Excel Sheet`}
                    value={sheet}
                    onChange={(e) => onSheetChange(e.target.value)}
                  >
                    {sheets.map((s) => (
                      <option key={s} value={s}>
                        {s}
                      </option>
                    ))}
                  </select>
                </div>
              )}
            </>
          ) : (
            <textarea
              className="checker-textarea"
              value={query}
              onChange={(e) => onQueryChange(e.target.value)}
              placeholder={`Enter SQL query for ${side.toLowerCase()} database...`}
            />
          )}
        </div>
      </div>
    );
  }

  return (
    <div className="workspace-layout">
      <aside className="sidebar" aria-label="Main navigation">
        <div>
          <div className="brand-header">
            <div className="brand-logo" aria-hidden="true">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2">
                <rect x="3" y="4" width="8" height="16" rx="2" />
                <rect x="13" y="4" width="8" height="16" rx="2" opacity="0.65" />
              </svg>
            </div>
            <div>
              <div className="brand-name">Oyon</div>
              <div className="brand-tag">Data Diff Platform</div>
            </div>
          </div>

          <nav className="nav-list">
            <button
              type="button"
              className={`nav-item ${activeTab === 'diffs' ? 'active' : ''}`}
              onClick={() => setActiveTab('diffs')}
            >
              Checker
            </button>
            <button
              type="button"
              className={`nav-item ${activeTab === 'connections' ? 'active' : ''}`}
              onClick={() => setActiveTab('connections')}
            >
              Connection
            </button>
          </nav>
        </div>
      </aside>

      <div className="main-area">
        <header className="topbar">
          <h1 className="page-title">{tabTitle[activeTab]}</h1>

          <div className="topbar-controls">
            <div className="search-box">
              <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="#64748b" strokeWidth="2">
                <circle cx="11" cy="11" r="8" />
                <path d="m21 21-4.3-4.3" />
              </svg>
              <input
                type="text"
                placeholder="Filter connections..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
              />
            </div>
            <button type="button" className="primary-btn" onClick={() => setShowModal(true)}>
              + New Connection
            </button>
          </div>
        </header>

        <main className="content-body">
          {error && <div className="alert-banner">{error}</div>}

          {activeTab === 'diffs' ? (
            <section className="checker-layout">
              <div className="checker-pair">
                {renderCheckerColumn(
                  'Source',
                  sourceConnId,
                  setSourceConnId,
                  sourceFile,
                  setSourceFile,
                  sourceSheets,
                  setSourceSheets,
                  sourceSheet,
                  setSourceSheet,
                  sourceQuery,
                  setSourceQuery
                )}
                {renderCheckerColumn(
                  'Target',
                  targetConnId,
                  setTargetConnId,
                  targetFile,
                  setTargetFile,
                  targetSheets,
                  setTargetSheets,
                  targetSheet,
                  setTargetSheet,
                  targetQuery,
                  setTargetQuery
                )}
              </div>

              <div className="checker-action-row">
                <button
                  type="button"
                  className="primary-btn"
                  onClick={() => void handleRunCheck()}
                  disabled={checking}
                >
                  {checking ? 'Comparing...' : 'Run Diff Check'}
                </button>
              </div>

              <div className="panel-card">
                <div className="panel-header">
                  <h2 className="panel-title">Comparison Result</h2>
                  <div className="diff-badges">
                    <span className="diff-pill matched">Matched: {diffResult?.matchedCount ?? 0}</span>
                    <span className="diff-pill modified">Modified: {diffResult?.modifiedCount ?? 0}</span>
                    <span className="diff-pill added">Added: {diffResult?.addedCount ?? 0}</span>
                    <span className="diff-pill removed">Removed: {diffResult?.removedCount ?? 0}</span>
                  </div>
                </div>

                {!diffResult ? (
                  <p className="muted-text">
                    Select source and target above, then click <strong>Run Diff Check</strong> to compare real data.
                  </p>
                ) : diffResult.differences.length === 0 ? (
                  <p className="muted-text">
                    No differences found — all {diffResult.matchedCount} rows match identically.
                  </p>
                ) : (
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Row Key</th>
                        <th>Column</th>
                        <th>Source Value</th>
                        <th>Target Value</th>
                        <th>Status</th>
                      </tr>
                    </thead>
                    <tbody>
                      {diffResult.differences.map((row, idx) => (
                        <tr key={`${row.rowKey}-${row.column}-${idx}`}>
                          <td>
                            <span className="diff-code">{row.rowKey}</span>
                          </td>
                          <td>{row.column}</td>
                          <td>
                            <span className="diff-code">{row.sourceValue}</span>
                          </td>
                          <td>
                            <span className="diff-code">{row.targetValue}</span>
                          </td>
                          <td>
                            <span className={`diff-pill ${row.status.toLowerCase()}`}>
                              {row.status}
                            </span>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                )}
              </div>
            </section>
          ) : (
            <section className="panel-card">
              <div className="panel-header">
                <h2 className="panel-title">Configured Connections</h2>
                <button
                  type="button"
                  className="secondary-btn"
                  onClick={() => setActiveTab('diffs')}
                >
                  Open Checker →
                </button>
              </div>

              {filteredConnections.length === 0 ? (
                <p className="muted-text">
                  No database connections configured yet. Click <strong>+ New Connection</strong> to add a database connection, or open <strong>Checker</strong> to compare CSV, TSV, or Excel files right away.
                </p>
              ) : (
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Provider</th>
                      <th>Target</th>
                      <th>Key</th>
                      <th />
                    </tr>
                  </thead>
                  <tbody>
                    {filteredConnections.map((c) => (
                      <tr key={c.id}>
                        <td><strong>{c.name}</strong></td>
                        <td>{c.providerType}</td>
                        <td className="muted-text">{c.host}:{c.port}/{c.databaseName}</td>
                        <td><span className="badge-tag">{c.keyVersion}</span></td>
                        <td>
                          <button
                            type="button"
                            className="icon-delete"
                            onClick={() => void handleDelete(c.id)}
                            title="Delete connection"
                          >
                            ✕
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </section>
          )}
        </main>
      </div>

      {showModal && (
        <div className="modal-backdrop" onClick={() => setShowModal(false)}>
          <div className="modal-card" onClick={(e) => e.stopPropagation()}>
            <div className="panel-header">
              <h2 className="panel-title">Add Database Connection</h2>
              <button
                type="button"
                className="icon-delete"
                onClick={() => setShowModal(false)}
              >
                ✕
              </button>
            </div>
            <form onSubmit={handleSubmit}>
              <div className="form-grid">
                <input
                  className="field-input full"
                  placeholder="Connection Name (e.g. Primary Postgres)"
                  value={form.name}
                  onChange={(e) => setForm({ ...form, name: e.target.value })}
                  required
                />
                <select
                  className="field-input"
                  value={form.providerType}
                  onChange={(e) => setForm({ ...form, providerType: e.target.value })}
                >
                  <option value="PostgreSQL">PostgreSQL</option>
                  <option value="SqlServer">SQL Server</option>
                  <option value="MySQL">MySQL</option>
                </select>
                <input
                  className="field-input"
                  type="number"
                  placeholder="Port"
                  value={form.port}
                  onChange={(e) => setForm({ ...form, port: Number(e.target.value) })}
                  required
                />
                <input
                  className="field-input"
                  placeholder="Host"
                  value={form.host}
                  onChange={(e) => setForm({ ...form, host: e.target.value })}
                  required
                />
                <input
                  className="field-input"
                  placeholder="Database Name"
                  value={form.databaseName}
                  onChange={(e) => setForm({ ...form, databaseName: e.target.value })}
                  required
                />
                <input
                  className="field-input"
                  placeholder="Username"
                  value={form.username}
                  onChange={(e) => setForm({ ...form, username: e.target.value })}
                  required
                />
                <input
                  className="field-input"
                  type="password"
                  placeholder="Password"
                  value={form.password}
                  onChange={(e) => setForm({ ...form, password: e.target.value })}
                  required
                />
              </div>
              <div className="modal-actions">
                <button
                  type="button"
                  className="secondary-btn"
                  onClick={() => setShowModal(false)}
                >
                  Cancel
                </button>
                <button type="submit" className="primary-btn" disabled={saving}>
                  {saving ? 'Saving...' : 'Save Connection'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
