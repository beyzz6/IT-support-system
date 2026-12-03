import { useEffect, useState } from "react";
import DashboardCard from "../components/DashboardCard";
import Navbar from "../components/Navbar";
import { EmptyState, LoadingState } from "../components/Feedback";
import DepartmentFilter from "../components/DepartmentFilter";
import useDepartments from "../services/useDepartments";
import api from "../services/api";

const initialDates = { from: "", to: "", departmentId: "" };
const number = new Intl.NumberFormat("en", { maximumFractionDigits: 2 });
const hours = (value) => value == null ? "N/A" : `${number.format(value)} h`;

function TechnicianPerformancePage() {
  const departments = useDepartments();
  const [dates, setDates] = useState(initialDates);
  const [filters, setFilters] = useState(initialDates);
  const [revision, setRevision] = useState(0);
  const [search, setSearch] = useState("");
  const [result, setResult] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [dateError, setDateError] = useState("");

  useEffect(() => {
    const controller = new AbortController();
    api.get("/Analytics/technicians", {
      params: { from: filters.from || undefined, to: filters.to || undefined, departmentId: filters.departmentId || undefined },
      signal: controller.signal,
    }).then(({ data }) => {
      if (!controller.signal.aborted) setResult(data);
    }).catch((requestError) => {
      if (controller.signal.aborted) return;

      const status = requestError.response?.status;
      if (status === 403) {
        setError("Only administrators can view technician analytics.");
      } else if (status === 401) {
        setError("Your session has expired. Sign in again to view analytics.");
      } else {
        setError("Unable to load technician analytics. Try refreshing.");
      }
    }).finally(() => {
      if (!controller.signal.aborted) setLoading(false);
    });

    return () => controller.abort();
  }, [filters, revision]);

  function reload() {
    setLoading(true);
    setError("");
    setResult(null);
    setRevision((value) => value + 1);
  }

  function applyFilters(event) {
    event.preventDefault();
    if (dates.from && dates.to && dates.from > dates.to) {
      setDateError("The start date must be on or before the end date.");
      return;
    }

    setDateError("");
    setFilters(dates);
    reload();
  }

  const summary = result?.summary;
  const technicians = result?.technicians.filter(({ fullName }) =>
    fullName.toLowerCase().includes(search.trim().toLowerCase())) ?? [];

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <div className="d-flex justify-content-between align-items-start flex-wrap gap-3 mb-4">
          <div>
            <h1 className="h3 fw-bold">Technician Performance</h1>
            <p className="text-muted mb-0">Incidents are counted under their current assignee. Dates filter when incidents were created (UTC).</p>
          </div>
          <button className="btn btn-outline-secondary btn-sm rounded-pill px-3 fw-semibold" onClick={reload} disabled={loading}>
            <i className="bi bi-arrow-clockwise me-1" aria-hidden="true"></i> Refresh
          </button>
        </div>

        <form className="row g-3 align-items-end mb-4" onSubmit={applyFilters}>
          <div className="col-sm-auto">
            <label htmlFor="analytics-from" className="form-label">From</label>
            <input id="analytics-from" type="date" className="form-control" value={dates.from}
              onChange={(event) => setDates({ ...dates, from: event.target.value })} />
          </div>
          <div className="col-sm-auto">
            <label htmlFor="analytics-to" className="form-label">To</label>
            <input id="analytics-to" type="date" className="form-control" value={dates.to}
              onChange={(event) => setDates({ ...dates, to: event.target.value })} />
          </div>
          <div className="col-sm-auto">
            <DepartmentFilter id="analytics-department" value={dates.departmentId} departments={departments}
              onChange={(value) => setDates({ ...dates, departmentId: value })} />
          </div>
          <div className="col-sm-auto">
            <button type="submit" className="btn btn-primary">Apply filters</button>
            <button type="button" className="btn btn-outline-secondary ms-2" onClick={() => {
              setDates(initialDates);
              setFilters(initialDates);
              setSearch("");
              setDateError("");
              reload();
            }}>Clear</button>
          </div>
          <div className="col-sm">
            <label htmlFor="analytics-search" className="form-label">Search technicians</label>
            <input id="analytics-search" type="search" className="form-control" value={search}
              onChange={(event) => setSearch(event.target.value)} placeholder="Search by name" />
          </div>
        </form>

        {dateError && <div className="alert alert-danger" role="alert">{dateError}</div>}
        {error && <div className="alert alert-danger" role="alert">{error}</div>}
        {loading && <LoadingState skeleton>Loading technician analytics…</LoadingState>}

        {summary && (
          <>
            <div className="row g-3">
              <DashboardCard title="Total Assigned" value={summary.totalAssigned} icon="bi-people"
                tone="info" subtitle={`Across ${summary.technicianCount} technicians`} />
              <DashboardCard title="Open Incidents" value={summary.openIncidents} icon="bi-exclamation-circle"
                tone="warning" subtitle={`${summary.openCriticalIncidents} critical`} />
              <DashboardCard title="Resolution Rate" value={`${number.format(summary.resolutionRate)}%`} icon="bi-check-circle"
                tone="positive" subtitle={`${summary.resolvedIncidents} resolved incidents`} />
              <DashboardCard title="Average Resolution" value={hours(summary.averageResolutionHours)} icon="bi-clock"
                tone="info" subtitle="Incidents with recorded resolution times" />
            </div>

            {summary.totalAssigned === 0 && <p className="text-muted">No assigned incidents match the selected dates.</p>}
            {technicians.length === 0 && (
              <EmptyState>{summary.technicianCount === 0 ? "No technicians found." : "No technicians match your search."}</EmptyState>
            )}

            {technicians.length > 0 && (
              <>
                <div className="row g-3 mb-4">
                  <div className="col-lg-6">
                    <TechnicianBarChart title="Resolution Rate by Technician" id="resolution-chart"
                      description="Resolved and closed incidents as a share of assigned incidents."
                      technicians={technicians} metric="resolutionRate" color="bg-success"
                      label={(technician) => `${number.format(technician.resolutionRate)}%`} />
                  </div>
                  <div className="col-lg-6">
                    <TechnicianBarChart title="Workload Distribution" id="workload-chart"
                      description="Share of the team's open incidents in the selected date range."
                      technicians={technicians} metric="workloadShare" color="bg-primary"
                      label={(technician) => `${number.format(technician.workloadShare)}% (${technician.openIncidents} open)`} />
                  </div>
                </div>

                <section className="card enterprise-card p-4" aria-labelledby="performance-title">
                  <h2 id="performance-title" className="h5 fw-semibold mb-3">Technician Performance</h2>
                  <div className="table-responsive" tabIndex={0} role="region" aria-label="Technician performance">
                    <table className="table table-hover align-middle mb-0">
                      <thead className="table-light">
                        <tr>
                          <th scope="col">Technician</th><th scope="col">Assigned</th><th scope="col">Open</th>
                          <th scope="col">Resolved</th><th scope="col">Resolution Rate</th>
                          <th scope="col">Avg. Resolution</th><th scope="col">Open Critical</th>
                          <th scope="col">Workload Share</th>
                        </tr>
                      </thead>
                      <tbody>
                        {technicians.map((technician) => (
                          <tr key={technician.technicianId}>
                            <th scope="row">{technician.fullName}</th>
                            <td>{technician.totalAssigned}</td><td>{technician.openIncidents}</td>
                            <td>{technician.resolvedIncidents}</td><td>{number.format(technician.resolutionRate)}%</td>
                            <td>{hours(technician.averageResolutionHours)}</td><td>{technician.openCriticalIncidents}</td>
                            <td>{number.format(technician.workloadShare)}%</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </section>
              </>
            )}
          </>
        )}
      </main>
    </>
  );
}

function TechnicianBarChart({ title, id, description, technicians, metric, color, label }) {
  return (
    <section className="card enterprise-card h-100 p-4" aria-labelledby={id}>
      <h2 id={id} className="h5 fw-semibold">{title}</h2>
      <p className="small text-muted">{description}</p>
      <ul className="list-unstyled mb-0">
        {technicians.map((technician) => (
          <li key={technician.technicianId} className="mb-3">
            <div className="d-flex justify-content-between gap-3 small mb-1">
              <span className="fw-semibold">{technician.fullName}</span>
              <span className="text-nowrap">{label(technician)}</span>
            </div>
            <div className="progress" aria-hidden="true">
              <div className={`progress-bar ${color}`} style={{ width: `${technician[metric]}%` }} />
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}

export default TechnicianPerformancePage;
