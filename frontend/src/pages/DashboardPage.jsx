import { incidentPriorityTone, incidentStatusTone, matchesIncident } from "../services/incidentPresentation";
import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import api from "../services/api";
import Navbar from "../components/Navbar";
import DashboardCard from "../components/DashboardCard";
import DepartmentFilter from "../components/DepartmentFilter";
import useDepartments from "../services/useDepartments";
import { EmptyState, LoadingState } from "../components/Feedback";
import IncidentDetailModal from "../components/IncidentDetailModal";

function DashboardPage() {
  const [dashboard, setDashboard] = useState(null);
  const [incidents, setIncidents] = useState([]);
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);
  const [selectedIncidentId, setSelectedIncidentId] = useState(null);
  const [searchQuery, setSearchQuery] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [revision, setRevision] = useState(0);
  const [error, setError] = useState("");
  const departments = useDepartments(user?.role === "Admin");

  function refresh() {
    setLoading(true);
    setError("");
    setRevision((value) => value + 1);
  }

  useEffect(() => {
    const controller = new AbortController();
    const options = { signal: controller.signal, params: { departmentId: departmentId || undefined } };
    Promise.all([api.get("/Incident/me", options), api.get("/Incident/dashboard", options), api.get("/Incident", options)])
      .then(([me, snapshot, incidents]) => {
        if (controller.signal.aborted) return;
        setUser(me.data);
        setDashboard(snapshot.data);
        setIncidents(incidents.data);
      })
      .catch(() => {
        if (!controller.signal.aborted) setError("Unable to load Dashboard data. Try refreshing.");
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });
    return () => controller.abort();
  }, [departmentId, revision]);

  const filteredIncidents = incidents.filter((incident) => matchesIncident(incident, searchQuery));

  const open = (dashboard?.newIncidents ?? 0) + (dashboard?.pendingIncidents ?? 0) + (dashboard?.inProgressIncidents ?? 0);
  const resolved = (dashboard?.resolvedIncidents ?? 0) + (dashboard?.closedIncidents ?? 0);
  const combined = open + resolved;
  const sla = dashboard?.slaComplianceRate;

  return (
    <>
      <Navbar />

      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <section className="dashboard-hero" aria-labelledby="dashboard-title">
          <div>
            <h1 id="dashboard-title">Operations Dashboard</h1>
            <p>Track incident activity, critical tickets and SLA compliance.</p>
          </div>
          <div className="d-flex align-items-center flex-wrap gap-2">
            <button className="btn hero-secondary" onClick={refresh}><i className="bi bi-arrow-clockwise me-1" aria-hidden="true" /> Refresh</button>
            <Link to="/create-incident" className="btn hero-primary"><i className="bi bi-plus-lg me-1" aria-hidden="true" /> Report Incident</Link>
          </div>
        </section>

        {user?.role === "Admin" && <div className="mb-3 d-inline-block">
          <DepartmentFilter id="dashboard-department" value={departmentId} departments={departments}
            onChange={(value) => {
              setLoading(true);
              setError("");
              setDepartmentId(value);
            }} />
        </div>}
        {error ? <p className="alert alert-danger" role="alert">{error}</p> : loading ? (
          <LoadingState skeleton>Loading operations data…</LoadingState>
        ) : (
          <>
            {/* Metric Cards Grid */}
            <div className="row g-3 mb-4">
              <DashboardCard
                title="Total Incidents"
                value={dashboard?.totalIncidents ?? 0}
                icon="bi-journals"
                tone="info"
                subtitle="All logged tickets"
              />
              <DashboardCard
                title="New / Pending"
                value={(dashboard?.newIncidents ?? 0) + (dashboard?.pendingIncidents ?? 0)}
                icon="bi-exclamation-diamond-fill"
                tone="info"
                subtitle="Awaiting technician review"
              />
              <DashboardCard
                title="In Progress"
                value={dashboard?.inProgressIncidents ?? 0}
                icon="bi-gear-wide-connected"
                tone="warning"
                subtitle="Under active investigation"
              />
              <DashboardCard
                title="Resolved / Closed"
                value={(dashboard?.resolvedIncidents ?? 0) + (dashboard?.closedIncidents ?? 0)}
                icon="bi-check-circle-fill"
                tone="positive"
                subtitle="Finalized issues"
              />
            </div>

            <div className="row g-3 mb-4">
              <div className="col-md-6 col-xl-5">
                <section className="card enterprise-card p-4 h-100">
                  <h2 className="h6 fw-bold mb-3">Incident Distribution</h2>
                  <div className="distribution-bar mb-3" aria-hidden="true">
                    {open > 0 && <div className="distribution-open" style={{ width: (100 * open / combined) + "%" }} />}
                    {resolved > 0 && <div className="distribution-resolved" style={{ width: (100 * resolved / combined) + "%" }} />}
                  </div>
                  <div className="d-flex flex-wrap gap-3 small">
                    <span><i className="status-dot distribution-open" aria-hidden="true" />Open <strong>{open}</strong></span>
                    <span><i className="status-dot distribution-resolved" aria-hidden="true" />Resolved / closed <strong>{resolved}</strong></span>
                  </div>
                </section>
              </div>
              <div className="col-md-6 col-xl-4">
                <section className="card enterprise-card p-4 h-100">
                  <div className="d-flex align-items-start justify-content-between gap-2 mb-3">
                    <h2 className="h6 fw-bold mb-0">SLA Performance</h2>
                    <span className="semantic-badge tone-positive">{sla == null ? "N/A" : sla + "%"}</span>
                  </div>
                  {sla != null && <div className="progress mb-2" role="progressbar" aria-label="SLA compliance"
                    aria-valuenow={sla} aria-valuemin={0} aria-valuemax={100}>
                    <div className="progress-bar bg-success" style={{ width: sla + "%" }} />
                  </div>}
                  <p className="text-muted small mb-0">{sla == null ? "No measured SLA outcomes yet." : "Incidents resolved within their SLA target"}</p>
                </section>
              </div>
              <div className="col-xl-3">
                <section className="card enterprise-card p-4 h-100">
                  <h2 className="h6 fw-bold mb-2">Critical Incidents</h2>
                  <span className="semantic-badge tone-danger align-self-start">{dashboard?.criticalIncidents ?? 0} critical</span>
                  <p className="text-muted small mt-2 mb-0">High-priority incidents in the selected scope</p>
                </section>
              </div>
            </div>

            {/* Incidents Stream Table */}
            <div className="card enterprise-card p-4">
              <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-3 mb-3">
                <div>
                  <h5 className="fw-bold text-dark mb-1">
                    Recent Incidents
                  </h5>
                  <p className="text-muted mb-0 small">
                    Latest requests in the selected scope.
                  </p>
                </div>

                <div className="d-flex align-items-center gap-2">
                  <div className="input-group input-group-sm search-field">
                    <span className="input-group-text bg-light border-end-0">
                      <i className="bi bi-search text-muted" aria-hidden="true"></i>
                    </span>
                    <input
                      type="search" aria-label="Search recent incidents"
                      className="form-control bg-light border-start-0"
                      placeholder="Search incidents..."
                      value={searchQuery}
                      onChange={(e) => setSearchQuery(e.target.value)}
                    />
                  </div>
                  <Link to="/incidents" className="btn btn-outline-primary btn-sm text-nowrap">
                    View All
                  </Link>
                </div>
              </div>

              {filteredIncidents.length === 0 ? (
                <EmptyState>No incidents match the current filters.</EmptyState>
              ) : (
                <div className="table-responsive" tabIndex={0} role="region" aria-label="Recent incidents">
                  <table className="table table-enterprise align-middle mb-0">
                    <thead>
                      <tr className="text-uppercase text-muted" style={{ fontSize: "0.75rem", letterSpacing: "0.5px" }}>
                        <th style={{ width: "100px" }}>ID</th>
                        <th>Incident Title</th>
                        <th>Category</th>
                        <th>Priority</th>
                        <th>Status</th>
                        <th>Reported By</th>
                        <th>Assigned Tech</th>
                        <th className="text-end">Actions</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredIncidents.slice(0, 8).map((inc) => (
                        <tr key={inc.id}>
                          <td>
                            <span className="font-monospace fw-bold text-primary">INC-{inc.id}</span>
                          </td>
                          <td>
                            <div className="fw-semibold text-dark mb-0 text-truncate" style={{ maxWidth: "260px" }}>
                              {inc.title}
                            </div>
                          </td>
                          <td>
                            <span className="category-pill">{inc.category}</span>
                          </td>
                          <td>
                            <span className={`badge-priority ${incidentPriorityTone(inc.priority)}`}>
                              {inc.priority}
                            </span>
                          </td>
                          <td>
                            <span className={`badge-status ${incidentStatusTone(inc.status)}`}>
                              <i className="bi bi-circle-fill" style={{ fontSize: "0.5rem" }} aria-hidden="true"></i>
                              {inc.status}
                            </span>
                          </td>
                          <td>
                            <span className="fw-medium text-dark">{inc.createdBy}</span>
                          </td>
                          <td>
                            {inc.assignedTo ? (
                              <span className="fw-semibold text-primary" style={{ fontSize: "0.85rem" }}>
                                <i className="bi bi-person-check me-1" aria-hidden="true"></i>{inc.assignedTo}
                              </span>
                            ) : (
                              <span className="semantic-badge">Unassigned</span>
                            )}
                          </td>
                          <td className="text-end">
                            <button
                              className="btn btn-sm btn-light border fw-semibold rounded-pill px-3"
                              onClick={() => setSelectedIncidentId(inc.id)}
                            >
                              Details <i className="bi bi-chevron-right ms-1" aria-hidden="true"></i>
                            </button>
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </>
        )}
      </main>

      {/* Incident Detail Modal Drawer */}
      {selectedIncidentId && (
        <IncidentDetailModal
          incidentId={selectedIncidentId}
          user={user}
          onClose={() => setSelectedIncidentId(null)}
          onRefresh={refresh}
        />
      )}
    </>
  );
}

export default DashboardPage;
