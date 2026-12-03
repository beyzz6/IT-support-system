import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import api from "../services/api";
import Navbar from "../components/Navbar";
import DashboardCard from "../components/DashboardCard";
import DepartmentFilter from "../components/DepartmentFilter";
import useDepartments from "../services/useDepartments";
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

  const filteredIncidents = incidents.filter((inc) => {
    if (!searchQuery) return true;
    const q = searchQuery.toLowerCase();
    return (
      inc.title?.toLowerCase().includes(q) ||
      inc.description?.toLowerCase().includes(q) ||
      inc.id?.toString().includes(q) ||
      inc.createdBy?.toLowerCase().includes(q)
    );
  });

  const getStatusBadgeClass = (st) => {
    const s = (st || "").toLowerCase();
    if (s === "new" || s === "bekliyor") return "new";
    if (s === "in progress" || s === "devam ediyor") return "in-progress";
    if (s === "pending") return "pending";
    if (s === "resolved" || s === "tamamlandı") return "resolved";
    if (s === "closed") return "closed";
    return "new";
  };

  const getPriorityBadgeClass = (pr) => {
    const p = (pr || "").toLowerCase();
    if (p.includes("p1") || p.includes("critical") || p.includes("yüksek")) return "p1-critical";
    if (p.includes("p2") || p.includes("high")) return "p2-high";
    if (p.includes("p3") || p.includes("medium") || p.includes("orta")) return "p3-medium";
    return "p4-low";
  };

  return (
    <>
      <Navbar />

      <div className="container-fluid px-4 py-4">
        {/* Header Title Section */}
        <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center mb-4 pb-2 border-bottom">
          <div>
            <div className="d-flex align-items-center gap-2">
              <h2 className="fw-bold text-dark mb-0">Operations Command Center</h2>
              <span className="badge bg-primary bg-opacity-10 text-primary fw-semibold px-2.5 py-1">
                Live System
              </span>
            </div>
            <p className="text-muted mb-0 small">
              Real-time monitoring of IT services, incident queue, and resolution metrics.
            </p>
          </div>

          <div className="d-flex align-items-center gap-2 mt-3 mt-md-0">
            <button className="btn btn-outline-secondary btn-sm rounded-pill px-3 fw-semibold" onClick={refresh}>
              <i className="bi bi-arrow-clockwise me-1"></i> Refresh
            </button>
            <Link to="/create-incident" className="btn btn-primary btn-sm rounded-pill px-3 fw-semibold shadow-sm">
              <i className="bi bi-plus-lg me-1"></i> Report Incident
            </Link>
          </div>
        </div>

        {user?.role === "Admin" && <div className="mb-3 d-inline-block">
          <DepartmentFilter id="dashboard-department" value={departmentId} departments={departments}
            onChange={(value) => {
              setLoading(true);
              setError("");
              setDepartmentId(value);
            }} />
        </div>}
        {error ? <p className="alert alert-danger" role="alert">{error}</p> : loading ? (
          <div className="text-center py-5">
            <div className="spinner-border text-primary" role="status"></div>
            <p className="mt-2 text-muted fw-medium">Loading Operations Analytics...</p>
          </div>
        ) : (
          <>
            {/* Metric Cards Grid */}
            <div className="row g-3 mb-4">
              <DashboardCard
                title="Total Incidents"
                value={dashboard?.totalIncidents ?? 0}
                icon="bi-journal-stack"
                color="linear-gradient(135deg, #2563eb, #1d4ed8)"
                subtitle="All logged tickets"
              />
              <DashboardCard
                title="New / Pending"
                value={(dashboard?.newIncidents ?? 0) + (dashboard?.pendingIncidents ?? 0)}
                icon="bi-exclamation-diamond-fill"
                color="linear-gradient(135deg, #0284c7, #0369a1)"
                subtitle="Awaiting technician review"
              />
              <DashboardCard
                title="Active In-Progress"
                value={dashboard?.inProgressIncidents ?? 0}
                icon="bi-gear-wide-connected"
                color="linear-gradient(135deg, #ea580c, #c2410c)"
                subtitle="Under active investigation"
              />
              <DashboardCard
                title="Resolved / Closed"
                value={(dashboard?.resolvedIncidents ?? 0) + (dashboard?.closedIncidents ?? 0)}
                icon="bi-check-circle-fill"
                color="linear-gradient(135deg, #059669, #047857)"
                subtitle="Finalized issues"
              />
            </div>

            {/* Operational Banner Widgets */}
            <div className="row g-3 mb-4">
              <div className="col-md-6 col-lg-8">
                <div className="card enterprise-card p-4 h-100">
                  <div className="d-flex justify-content-between align-items-center mb-3">
                    <h6 className="fw-bold text-dark mb-0">
                      <i className="bi bi-bar-chart-line-fill me-2 text-primary"></i>Service Level Agreement (SLA) Performance
                    </h6>
                    <span className="badge bg-success bg-opacity-10 text-success fw-bold px-3 py-1.5 rounded-pill">
                      {dashboard?.slaComplianceRate == null ? "N/A" : `${dashboard.slaComplianceRate}%`}
                    </span>
                  </div>

                  <div className="progress mb-2" style={{ height: "10px", borderRadius: "5px" }}>
                    <div
                      className="progress-bar bg-success"
                      role="progressbar"
                      style={{ width: `${dashboard?.slaComplianceRate ?? 0}%` }}
                    ></div>
                  </div>
                  <div className="d-flex justify-content-between text-muted" style={{ fontSize: "0.78rem" }}>
                    <span>Incidents resolved within their SLA target</span>
                  </div>
                </div>
              </div>

              <div className="col-md-6 col-lg-4">
                <div className="card enterprise-card p-4 h-100 border-start border-4 border-danger">
                  <div className="d-flex justify-content-between align-items-center mb-2">
                    <h6 className="fw-bold text-danger mb-0">
                      <i className="bi bi-bell-fill me-2"></i>P1 Critical Alerts
                    </h6>
                    <span className="badge bg-danger text-white fw-bold px-2.5 py-1 rounded-pill">
                      {dashboard?.criticalIncidents ?? 0} Critical
                    </span>
                  </div>
                  <p className="text-muted mb-0" style={{ fontSize: "0.85rem" }}>
                    High-priority production outages requiring immediate technician escalation.
                  </p>
                </div>
              </div>
            </div>

            {/* Incidents Stream Table */}
            <div className="card enterprise-card p-4">
              <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-3 mb-3">
                <div>
                  <h5 className="fw-bold text-dark mb-1">
                    <i className="bi bi-list-stars me-2 text-primary"></i>Recent Incidents Stream
                  </h5>
                  <p className="text-muted mb-0 small">
                    Showing latest incident requests across departments.
                  </p>
                </div>

                <div className="d-flex align-items-center gap-2">
                  <div className="input-group input-group-sm" style={{ width: "260px" }}>
                    <span className="input-group-text bg-light border-end-0">
                      <i className="bi bi-search text-muted"></i>
                    </span>
                    <input
                      type="text"
                      className="form-control bg-light border-start-0"
                      placeholder="Search incidents..."
                      value={searchQuery}
                      onChange={(e) => setSearchQuery(e.target.value)}
                    />
                  </div>
                  <Link to="/incidents" className="btn btn-outline-primary btn-sm fw-semibold rounded-pill px-3">
                    View All
                  </Link>
                </div>
              </div>

              {filteredIncidents.length === 0 ? (
                <div className="text-center py-5 bg-light rounded-3">
                  <i className="bi bi-inbox fs-1 text-muted opacity-50 d-block mb-2"></i>
                  <p className="text-muted fw-medium mb-0">No incidents match your current search criteria.</p>
                </div>
              ) : (
                <div className="table-responsive">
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
                            <span className={`badge-priority ${getPriorityBadgeClass(inc.priority)}`}>
                              {inc.priority}
                            </span>
                          </td>
                          <td>
                            <span className={`badge-status ${getStatusBadgeClass(inc.status)}`}>
                              <i className="bi bi-circle-fill" style={{ fontSize: "0.5rem" }}></i>
                              {inc.status}
                            </span>
                          </td>
                          <td>
                            <span className="fw-medium text-dark">{inc.createdBy}</span>
                          </td>
                          <td>
                            {inc.assignedTo ? (
                              <span className="fw-semibold text-primary" style={{ fontSize: "0.85rem" }}>
                                <i className="bi bi-person-check me-1"></i>{inc.assignedTo}
                              </span>
                            ) : (
                              <span className="badge bg-secondary opacity-75">Unassigned</span>
                            )}
                          </td>
                          <td className="text-end">
                            <button
                              className="btn btn-sm btn-light border fw-semibold rounded-pill px-3"
                              onClick={() => setSelectedIncidentId(inc.id)}
                            >
                              Details <i className="bi bi-chevron-right ms-1"></i>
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
      </div>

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
