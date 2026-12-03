import { useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import { EmptyState, LoadingState } from "../components/Feedback";
import DepartmentFilter from "../components/DepartmentFilter";
import useDepartments from "../services/useDepartments";
import DashboardCard from "../components/DashboardCard";
import { SlaBadge, SlaCountdown, SlaDeadline, SlaDuration } from "../components/SlaStatus";
import api from "../services/api";
import { liveSlaReport, slaStatuses } from "../services/sla";

const initialFilters = { search: "", from: "", to: "", priority: "", technicianId: "", status: "", departmentId: "" };
const priorities = ["P1 - Critical", "P2 - High", "P3 - Medium", "P4 - Low"];
const rate = (value) => value == null ? "N/A" : `${value}%`;

function SlaManagementPage() {
  const departments = useDepartments();
  const [draft, setDraft] = useState(initialFilters);
  const [request, setRequest] = useState({ filters: initialFilters });
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [filterError, setFilterError] = useState("");
  const [clock, setClock] = useState(() => performance.now());

  useEffect(() => {
    const timer = setInterval(() => setClock(performance.now()), 1000);
    return () => clearInterval(timer);
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    const options = {
      params: Object.fromEntries(Object.entries(request.filters)
        .filter(([name, value]) => name !== "status" && value !== "")),
      signal: controller.signal,
    };
    Promise.all([
      api.get("/Sla/incidents", options).then(({ data }) => ({
        rows: data,
        serverTime: Date.parse(data[0]?.sla.evaluatedAtUtc),
        receivedAt: performance.now(),
      })),
      api.get("/Incident/technicians", { signal: controller.signal }),
    ]).then(([snapshot, technicians]) => {
      if (!controller.signal.aborted) setData({
        ...snapshot, technicians: technicians.data,
      });
    }).catch((err) => {
      if (controller.signal.aborted) return;
      setError(err.response?.status === 401 ? "Your session has expired. Sign in again."
        : err.response?.status === 403 ? "Only administrators can view SLA management."
          : "Unable to load SLA data. Try refreshing.");
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false);
    });
    return () => controller.abort();
  }, [request]);

  function load(filters) {
    setLoading(true);
    setError("");
    setRequest({ filters });
  }

  function applyFilters(event) {
    event.preventDefault();
    if (draft.from && draft.to && draft.from > draft.to) {
      setFilterError("The start date must be on or before the end date.");
      return;
    }
    setFilterError("");
    load(draft);
  }

  const update = (event) => setDraft({ ...draft, [event.target.name]: event.target.value });
  const now = data ? data.serverTime + Math.max(clock - data.receivedAt, 0) : 0;
  const summary = data && liveSlaReport(data.rows, request.filters.status, now);

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <div className="d-flex flex-wrap justify-content-between gap-3 mb-4">
          <div>
            <h1 className="h3 fw-bold">SLA Management</h1>
            <p className="text-muted mb-0">Dates filter incident creation (UTC). The chart groups by current priority, and each outcome uses the target recorded at creation.</p>
          </div>
          <button type="button" className="btn btn-outline-secondary btn-sm rounded-pill align-self-start"
            disabled={loading} onClick={() => load(request.filters)}>
            <i className="bi bi-arrow-clockwise me-1" aria-hidden="true"></i>Refresh
          </button>
        </div>
        <form className="row g-3 align-items-end mb-4" onSubmit={applyFilters}>
          <div className="col-md">
            <label className="form-label" htmlFor="sla-search">Search incidents</label>
            <input id="sla-search" type="search" name="search" className="form-control" value={draft.search}
              placeholder="Title or incident ID" onChange={update} />
          </div>
          {["from", "to"].map((name) => (
            <div className="col-sm-auto" key={name}>
              <label className="form-label text-capitalize" htmlFor={`sla-${name}`}>{name}</label>
              <input id={`sla-${name}`} type="date" className="form-control" name={name} value={draft[name]} onChange={update} />
            </div>
          ))}
          <SlaFilter name="priority" label="Priority" value={draft.priority} onChange={update}
            options={priorities.map((value) => ({ value, label: value }))} />
          <SlaFilter name="technicianId" label="Assignee" value={draft.technicianId} onChange={update}
            options={(data?.technicians ?? []).map((user) => ({ value: user.id, label: user.fullName }))} />
          <SlaFilter name="status" label="SLA status" value={draft.status} onChange={update}
            options={slaStatuses.map((value) => ({ value, label: value }))} />
          <div className="col-sm-auto"><DepartmentFilter id="sla-department" value={draft.departmentId} departments={departments}
            onChange={(value) => setDraft({ ...draft, departmentId: value })} /></div>
          <div className="col-sm-auto d-flex gap-2">
            <button className="btn btn-primary" type="submit">Apply filters</button>
            <button className="btn btn-outline-secondary" type="button" onClick={() => {
              setDraft(initialFilters);
              setFilterError("");
              load(initialFilters);
            }}>Clear</button>
          </div>
        </form>
        {filterError && <p className="alert alert-warning" role="alert">{filterError}</p>}
        {loading && <LoadingState skeleton>Loading SLA data…</LoadingState>}
        {error && <p className="alert alert-danger" role="alert">{error}</p>}
        {!loading && !error && summary && (
          <>
            <div className="row g-3">
              <DashboardCard title="SLA Compliance" value={rate(summary.complianceRate)} icon="bi-check-circle" tone="positive"
                subtitle={`${summary.slaMet} met · ${summary.slaMissed} missed`} />
              <DashboardCard title="Within SLA" value={summary.withinSla} icon="bi-clock" tone="info" />
              <DashboardCard title="At Risk" value={summary.atRisk.length} icon="bi-exclamation-triangle" tone="warning" />
              <DashboardCard title="Breached" value={summary.breached.length} icon="bi-alarm" tone="danger" />
            </div>
            <p className="text-muted small">{summary.totalEvaluated} evaluated · {summary.unknown} unknown</p>
            {summary.incidents.length === 0 ? <EmptyState>No incidents match the selected filters.</EmptyState> : (
              <>
                <section className="card enterprise-card p-4 mb-4">
                  <h2 className="h5">SLA Compliance by Current Priority</h2>
                  <ul className="list-unstyled mb-0">
                    {summary.priorityCompliance.map((row) => (
                      <li className="mb-3" key={row.priority}>
                        <div className="d-flex justify-content-between gap-3">
                          <span>{row.priority}</span><span>{rate(row.complianceRate)}</span>
                        </div>
                        <div className="progress mt-1" aria-hidden="true">
                          <div className="progress-bar bg-success" style={{ width: `${row.complianceRate ?? 0}%` }} />
                        </div>
                      </li>
                    ))}
                  </ul>
                </section>
                <IncidentTable title="At-Risk Incidents" rows={summary.atRisk} />
                <IncidentTable title="Breached Incidents" rows={summary.breached} />
                <IncidentTable title="All Matching Incidents" rows={summary.incidents} />
              </>
            )}
          </>
        )}
      </main>
    </>
  );
}

function SlaFilter({ name, label, value, onChange, options }) {
  return (
    <div className="col-sm-auto">
      <label className="form-label" htmlFor={`sla-${name}`}>{label}</label>
      <select className="form-select" id={`sla-${name}`} name={name} value={value} onChange={onChange}>
        <option value="">All</option>
        {options.map((option) => <option key={option.value} value={option.value}>{option.label}</option>)}
      </select>
    </div>
  );
}

function IncidentTable({ title, rows }) {
  return (
    <section className="card enterprise-card p-4 mb-4">
      <h2 className="h5">{title}</h2>
      {rows.length === 0 ? <p className="text-muted mb-0">No matching incidents.</p> : (
        <div className="table-responsive" tabIndex={0} role="region" aria-label="SLA data">
          <table className="table table-hover align-middle mb-0" aria-label={title}>
            <thead><tr>
              <th scope="col">Incident</th><th scope="col">Current Priority</th><th scope="col">Assignee</th>
              <th scope="col">Recorded Target</th>
              <th scope="col">SLA Deadline</th><th scope="col">Time Remaining</th><th scope="col">SLA Status</th>
            </tr></thead>
            <tbody>{rows.map((row) => (
              <tr key={row.id}>
                <th scope="row">INC-{row.id} · {row.title}</th>
                <td>{row.priority}</td><td>{row.assignedTo ?? "Unassigned"}</td>
                <td><SlaDuration hours={row.sla.targetHours} /></td>
                <td><SlaDeadline value={row.sla.deadlineUtc} /></td>
                <td><SlaCountdown sla={row.sla} /></td>
                <td><SlaBadge sla={row.sla} /></td>
              </tr>
            ))}</tbody>
          </table>
        </div>
      )}
    </section>
  );
}

export default SlaManagementPage;
