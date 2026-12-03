import { useEffect, useRef, useState } from "react";
import Navbar from "../components/Navbar";
import { LoadingState, StatusToast } from "../components/Feedback";
import api from "../services/api";

const types = [
  ["incidents", "Incident Report"], ["technician-performance", "Technician Performance Report"],
  ["sla-compliance", "SLA Compliance Report"], ["workload", "Workload Report"],
  ["priority-distribution", "Priority Distribution Report"], ["category-distribution", "Category Distribution Report"],
  ["executive-summary", "Executive Summary"],
];
const empty = { from: "", to: "", technicianId: "", priority: "", status: "", category: "", departmentId: "" };
const parameters = (query) => Object.fromEntries(Object.entries(query).filter(([, value]) => value !== ""));
const pairs = (items = []) => items.map(item => [item, item]);

async function errorMessage(error, fallback) {
  const response = error.response;
  if ([401, 403].includes(response?.status)) return "You do not have access to this report.";
  if (response?.status === 429) return "Reporting is busy. Try again in a moment.";
  if (response?.status !== 400) return fallback;
  try {
    const body = response.data instanceof Blob ? JSON.parse(await response.data.text()) : response.data;
    return typeof body?.message === "string" ? body.message : "Check the report filters.";
  } catch { return fallback; }
}

function cell(value, unit) {
  if (value == null) return "N/A";
  if (unit === "date") return value.slice(0, 16).replace("T", " ");
  return unit === "%" ? `${value}%` : unit === "h" ? `${value} h` : value;
}

function ReportTable({ table }) {
  const bars = table.chartColumn == null ? [] : [...table.rows]
    .sort((a, b) => b[table.chartColumn] - a[table.chartColumn]).slice(0, 8);
  const max = Math.max(1, ...bars.map(row => row[table.chartColumn]));
  return (
    <section className="card enterprise-card p-3 mb-3">
      <h3 className="h6 fw-bold">{table.title}</h3>
      {bars.length > 0 && <ul className="list-unstyled small" aria-label={`${table.title} chart, up to 8 preview groups`}>
        {bars.map((r, i) => <li key={i} className="mb-2">
          <div className="d-flex justify-content-between gap-2"><span>{r[0]}</span><span>{r[table.chartColumn]}</span></div>
          <div className="progress" style={{ height: 6 }} aria-hidden="true"><div className="progress-bar"
            style={{ width: `${100 * r[table.chartColumn] / max}%` }} /></div>
        </li>)}
      </ul>}
      {table.rowCount > table.rows.length &&
        <p className="small text-muted">Showing {table.rows.length} of {table.rowCount} rows. Exports include all rows.</p>}
      {table.rows.length === 0 && <p className="text-muted mb-0">No matching rows.</p>}
      {(table.rows.length > 0 || table.total) && <div className="table-responsive" tabIndex={0} role="region" aria-label="Report results">
        <table className="table table-sm table-striped align-middle mb-0">
          <thead><tr>{table.columns.map(c => <th key={c.label} scope="col">{c.label}</th>)}</tr></thead>
          <tbody>{table.rows.map((row, index) => <tr key={index}>
            {row.map((value, col) => <td key={col} className="text-break">{cell(value, table.columns[col].unit)}</td>)}
          </tr>)}</tbody>
          {table.total && <tfoot><tr>{table.total.map((value, col) =>
            <td key={col} className="fw-bold">{cell(value, table.columns[col].unit)}</td>)}</tr></tfoot>}
        </table>
      </div>}
    </section>
  );
}

export default function ReportsPage() {
  const [draft, setDraft] = useState(empty);
  const [query, setQuery] = useState({ type: "incidents", ...empty });
  const [preview, setPreview] = useState(null);
  const [options, setOptions] = useState(null);
  const [optionsError, setOptionsError] = useState("");
  const [error, setError] = useState("");
  const [exportError, setExportError] = useState("");
  const [exporting, setExporting] = useState("");
  const [notice, setNotice] = useState("");
  const exportRequest = useRef(null);
  const current = preview?.query === query ? preview.data : null;
  useEffect(() => () => exportRequest.current?.abort(), []);

  useEffect(() => {
    const abort = new AbortController();
    api.get("/Reports/options", { signal: abort.signal })
      .then(({ data }) => { if (!abort.signal.aborted) setOptions(data); })
      .catch(async (err) => {
        const message = await errorMessage(err, "Unable to load report filter options.");
        if (!abort.signal.aborted) setOptionsError(message);
      });
    return () => abort.abort();
  }, []);

  useEffect(() => {
    const abort = new AbortController();
    api.get("/Reports/preview", { params: parameters(query), signal: abort.signal })
      .then(({ data }) => { if (!abort.signal.aborted) setPreview({ query, data }); })
      .catch(async (err) => {
        const message = await errorMessage(err, "Unable to load the report.");
        if (!abort.signal.aborted) setError(message);
      });
    return () => abort.abort();
  }, [query]);

  function apply(type, filters) {
    setError("");
    setExportError("");
    setNotice("");
    if (filters.from && filters.to && filters.from > filters.to) {
      setError("The start date must be on or before the end date.");
      return;
    }
    setQuery({ type, ...filters });
  }

  async function download(format) {
    if (exportRequest.current) return;
    const abort = new AbortController();
    exportRequest.current = abort;
    setExporting(format);
    setExportError("");
    setNotice("");
    try {
      const { data } = await api.get(`/Reports/export/${format}`, { params: parameters(query), responseType: "blob", signal: abort.signal });
      if (abort.signal.aborted) return;
      const url = URL.createObjectURL(data);
      const link = document.createElement("a");
      link.href = url;
      link.download = `${query.type}.${format === "excel" ? "xlsx" : "pdf"}`;
      document.body.append(link);
      link.click();
      link.remove();
      setNotice("Report download started.");
      setTimeout(() => URL.revokeObjectURL(url), 30_000);
    } catch (err) {
      const message = await errorMessage(err, "Unable to export the report.");
      if (!abort.signal.aborted) setExportError(message);
    } finally {
      exportRequest.current = null;
      if (!abort.signal.aborted) setExporting("");
    }
  }

  const change = (event) => setDraft({ ...draft, [event.target.name]: event.target.value });
  const filters = [
    ["technicianId", "Technician", (options?.technicians ?? []).map(t => [t.id, t.fullName])],
    ["departmentId", "Department", [[0, "Unassigned"], ...(options?.departments ?? []).map(d => [d.id, d.name])]],
    ["priority", "Priority", pairs(options?.priorities)],
    ["status", "Status", pairs(options?.statuses)],
    ["category", "Category", pairs(options?.categories)],
  ];

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <h1 className="h3 fw-bold">Reports</h1>
        <div className="row row-cols-2 row-cols-md-4 g-2 mb-4" aria-label="Report types">
          {types.map(([type, name]) => <div className="col" key={type}>
            <button type="button" className={`btn h-100 w-100 text-start ${query.type === type ? "btn-primary" : "btn-outline-secondary"}`}
              aria-pressed={query.type === type} disabled={Boolean(exporting)} onClick={() => apply(type, draft)}>{name}</button>
          </div>)}
        </div>
        <form className="card enterprise-card p-3 mb-3" onSubmit={(e) => { e.preventDefault(); apply(query.type, draft); }}>
          <p className="small text-muted mb-2">Dates filter incident creation in UTC, including both selected dates. Technician reports use current assignments.</p>
          <fieldset disabled={Boolean(exporting)}>
            <div className="row row-cols-1 row-cols-md-3 row-cols-xl-6 g-2 mb-3">
              {[["from", "Start date"], ["to", "End date"]].map(([name, label]) => <div className="col" key={name}>
                <label className="form-label" htmlFor={`report-${name}`}>{label}</label>
                <input className="form-control" id={`report-${name}`} type="date" name={name} value={draft[name]} onChange={change} />
              </div>)}
              {filters.map(([name, label, items]) => <div className="col" key={name}>
                <label className="form-label" htmlFor={`report-${name}`}>{label}</label>
                <select className="form-select" id={`report-${name}`} name={name} value={draft[name]} onChange={change}>
                  <option value="">All</option>
                  {items.map(([value, text]) => <option value={value} key={value}>{text}</option>)}
                </select>
              </div>)}
            </div>
            <button className="btn btn-primary me-2" type="submit">Apply filters</button>
            <button className="btn btn-outline-secondary" type="button" onClick={() => { setDraft(empty); apply(query.type, empty); }}>Clear filters</button>
          </fieldset>
        </form>
        {optionsError && <p role="alert" className="alert alert-warning">{optionsError}</p>}
        {error && <p role="alert" className="alert alert-danger">{error}</p>}
        {exportError && <p role="alert" className="alert alert-danger">{exportError}</p>}
        {notice && <StatusToast onClose={() => setNotice("")}>{notice}</StatusToast>}
        {!current && !error && <LoadingState skeleton>Loading report…</LoadingState>}
        {current && !error && <>
          <div className="d-flex flex-wrap justify-content-between gap-2 mb-3">
            <div><h2 className="h5 mb-1">{current.title}</h2><p className="small text-muted mb-0">{current.filters}</p></div>
            <div className="d-flex gap-2 align-items-start">
              {["excel", "pdf"].map(format => <button type="button" key={format} className="btn btn-outline-primary"
                disabled={Boolean(exporting)} onClick={() => download(format)}>
                {exporting === format ? "Exporting…" : `Export to ${format === "excel" ? "Excel" : "PDF"}`}
              </button>)}
            </div>
          </div>
          {current.recordCount === 0 && <p className="alert alert-info">No incidents match the selected filters.</p>}
          {current.tables.map(table => <ReportTable key={table.title} table={table} />)}
        </>}
      </main>
    </>
  );
}
