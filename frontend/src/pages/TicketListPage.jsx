import { SlaBadge } from "../components/SlaStatus";
import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import api from "../services/api";
import Navbar from "../components/Navbar";
import IncidentDetailModal from "../components/IncidentDetailModal";

function TicketListPage() {
  const [incidents, setIncidents] = useState([]);
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);
  const [selectedIncidentId, setSelectedIncidentId] = useState(null);
  const [searchParams, setSearchParams] = useSearchParams();
  const linkedIncident = searchParams.get("incident") || "";
  const incidentId = /^[1-9]\d{0,9}$/.test(linkedIncident) && Number(linkedIncident) <= 2147483647
    ? Number(linkedIncident) : selectedIncidentId;

  function closeIncident() {
    setSelectedIncidentId(null);
    if (searchParams.has("incident")) {
      const next = new URLSearchParams(searchParams);
      next.delete("incident");
      setSearchParams(next, { replace: true });
    }
  }

  // Filters
  const [searchQuery, setSearchQuery] = useState("");
  const [statusFilter, setStatusFilter] = useState("");
  const [priorityFilter, setPriorityFilter] = useState("");
  const [categoryFilter, setCategoryFilter] = useState("");

  const fetchUserAndIncidents = async () => {
    setLoading(true);
    try {
      const userRes = await api.get("/Incident/me");
      setUser(userRes.data);

      const res = await api.get("/Incident");
      setIncidents(res.data);
    } catch (err) {
      console.error("Error fetching incidents workspace data:", err);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    const request = setTimeout(fetchUserAndIncidents, 0);
    return () => clearTimeout(request);
  }, []);

  const handleDelete = async (id, e) => {
    e.stopPropagation();
    if (!window.confirm(`Are you sure you want to delete Incident INC-${id}?`)) return;

    try {
      await api.delete(`/Incident/${id}`);
      fetchUserAndIncidents();
    } catch (err) {
      alert("Failed to delete incident: " + (err.response?.data?.message || err.message));
    }
  };

  const filteredIncidents = incidents.filter((inc) => {
    if (statusFilter && inc.status?.toLowerCase() !== statusFilter.toLowerCase()) return false;
    if (priorityFilter && !inc.priority?.toLowerCase().includes(priorityFilter.toLowerCase())) return false;
    if (categoryFilter && inc.category?.toLowerCase() !== categoryFilter.toLowerCase()) return false;
    if (searchQuery) {
      const q = searchQuery.toLowerCase();
      const match =
        inc.title?.toLowerCase().includes(q) ||
        inc.description?.toLowerCase().includes(q) ||
        inc.id?.toString().includes(q) ||
        inc.createdBy?.toLowerCase().includes(q) ||
        (inc.assignedTo && inc.assignedTo.toLowerCase().includes(q));
      if (!match) return false;
    }
    return true;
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
        {/* Top Header */}
        <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center mb-4 pb-2 border-bottom">
          <div>
            <h2 className="fw-bold text-dark mb-1">
              <i className="bi bi-kanban me-2 text-primary"></i>Incidents Workspace
            </h2>
            <p className="text-muted mb-0 small">
              Comprehensive registry of reported IT issues, SLAs, and technical assignments.
            </p>
          </div>

          <div className="d-flex align-items-center gap-2 mt-3 mt-md-0">
            <button className="btn btn-outline-secondary btn-sm rounded-pill px-3 fw-semibold" onClick={fetchUserAndIncidents}>
              <i className="bi bi-arrow-clockwise me-1"></i> Refresh List
            </button>
            <Link to="/create-incident" className="btn btn-primary btn-sm rounded-pill px-3.5 fw-semibold shadow-sm">
              <i className="bi bi-plus-lg me-1"></i> Report Incident
            </Link>
          </div>
        </div>

        {/* Filters Toolbar */}
        <div className="card enterprise-card p-3.5 mb-4">
          <div className="row g-3 align-items-center">
            {/* Search Input */}
            <div className="col-12 col-md-4">
              <label className="form-label small fw-semibold text-muted mb-1">Search Keywords</label>
              <div className="input-group input-group-sm">
                <span className="input-group-text bg-light border-end-0">
                  <i className="bi bi-search text-muted"></i>
                </span>
                <input
                  type="text"
                  className="form-control bg-light border-start-0"
                  placeholder="Title, INC ID, reporter..."
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                />
              </div>
            </div>

            {/* Status Filter */}
            <div className="col-6 col-md-2">
              <label className="form-label small fw-semibold text-muted mb-1">Status</label>
              <select
                className="form-select form-select-sm bg-light"
                value={statusFilter}
                onChange={(e) => setStatusFilter(e.target.value)}
              >
                <option value="">All Statuses</option>
                <option value="New">New</option>
                <option value="In Progress">In Progress</option>
                <option value="Pending">Pending</option>
                <option value="Resolved">Resolved</option>
                <option value="Closed">Closed</option>
              </select>
            </div>

            {/* Priority Filter */}
            <div className="col-6 col-md-2">
              <label className="form-label small fw-semibold text-muted mb-1">Priority</label>
              <select
                className="form-select form-select-sm bg-light"
                value={priorityFilter}
                onChange={(e) => setPriorityFilter(e.target.value)}
              >
                <option value="">All Priorities</option>
                <option value="P1">P1 - Critical</option>
                <option value="P2">P2 - High</option>
                <option value="P3">P3 - Medium</option>
                <option value="P4">P4 - Low</option>
              </select>
            </div>

            {/* Category Filter */}
            <div className="col-6 col-md-3">
              <label className="form-label small fw-semibold text-muted mb-1">Category</label>
              <select
                className="form-select form-select-sm bg-light"
                value={categoryFilter}
                onChange={(e) => setCategoryFilter(e.target.value)}
              >
                <option value="">All Categories</option>
                <option value="Software & Applications">Software & Applications</option>
                <option value="Hardware & Equipment">Hardware & Equipment</option>
                <option value="Network & Connectivity">Network & Connectivity</option>
                <option value="Cloud & Infrastructure">Cloud & Infrastructure</option>
                <option value="Security & Access">Security & Access</option>
              </select>
            </div>

            {/* Reset Filters */}
            <div className="col-6 col-md-1 d-flex align-items-end">
              <button
                className="btn btn-link btn-sm text-decoration-none text-muted p-0 ms-auto"
                onClick={() => {
                  setSearchQuery("");
                  setStatusFilter("");
                  setPriorityFilter("");
                  setCategoryFilter("");
                }}
              >
                Reset
              </button>
            </div>
          </div>
        </div>

        {/* Incidents Table / Main Workspace Grid */}
        <div className="card enterprise-card p-4">
          <div className="d-flex justify-content-between align-items-center mb-3">
            <span className="text-muted fw-semibold" style={{ fontSize: "0.88rem" }}>
              Displaying <strong className="text-dark">{filteredIncidents.length}</strong> incidents
            </span>
          </div>

          {loading ? (
            <div className="text-center py-5">
              <div className="spinner-border text-primary" role="status"></div>
              <p className="mt-2 text-muted fw-medium">Loading workspace repository...</p>
            </div>
          ) : filteredIncidents.length === 0 ? (
            <div className="text-center py-5 bg-light rounded-3">
              <i className="bi bi-clipboard-x fs-1 text-muted opacity-50 d-block mb-2"></i>
              <h6 className="fw-bold text-dark">No Incidents Found</h6>
              <p className="text-muted mb-0 small">Try clearing filters or report a new incident.</p>
            </div>
          ) : (
            <div className="table-responsive">
              <table className="table table-enterprise align-middle mb-0">
                <thead>
                  <tr className="text-uppercase text-muted" style={{ fontSize: "0.75rem", letterSpacing: "0.5px" }}>
                    <th style={{ width: "90px" }}>INC ID</th>
                    <th>Title & Description</th>
                    <th>Category</th>
                    <th>Department</th>
                    <th>Priority</th>
                    <th>Status</th>
                    <th>SLA</th>
                    <th>Reported By</th>
                    <th>Assigned Tech</th>
                    <th>Created</th>
                    <th className="text-end">Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {filteredIncidents.map((inc) => (
                    <tr
                      key={inc.id}
                      style={{ cursor: "pointer" }}
                      onClick={() => setSelectedIncidentId(inc.id)}
                    >
                      <td>
                        <span className="font-monospace fw-bold text-primary">INC-{inc.id}</span>
                      </td>
                      <td>
                        <div>
                          <div className="fw-bold text-dark mb-0 text-truncate" style={{ maxWidth: "280px" }}>
                            {inc.title}
                          </div>
                          <small className="text-muted text-truncate d-block" style={{ maxWidth: "280px" }}>
                            {inc.description}
                          </small>
                        </div>
                      </td>
                      <td>
                        <span className="category-pill">{inc.category}</span>
                      </td>
                      <td>{inc.departmentName ?? "Unassigned"}</td>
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
                      <td><SlaBadge sla={inc.sla} /></td>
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
                      <td>
                        <span className="text-muted" style={{ fontSize: "0.8rem" }}>
                          {new Date(inc.createdAt).toLocaleDateString()}
                        </span>
                      </td>
                      <td className="text-end" onClick={(e) => e.stopPropagation()}>
                        <div className="d-flex align-items-center justify-content-end gap-1.5">
                          <button
                            className="btn btn-sm btn-outline-primary rounded-pill px-3 fw-semibold"
                            onClick={() => setSelectedIncidentId(inc.id)}
                          >
                            View
                          </button>
                          {user?.role === "Admin" && (
                            <button
                              className="btn btn-sm btn-outline-danger rounded-circle p-1"
                              style={{ width: 30, height: 30 }}
                              title="Delete Incident"
                              onClick={(e) => handleDelete(inc.id, e)}
                            >
                              <i className="bi bi-trash"></i>
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>

      {/* Incident Detail Modal */}
      {incidentId && (
        <IncidentDetailModal
          key={incidentId}
          incidentId={incidentId}
          user={user}
          onClose={closeIncident}
          onRefresh={fetchUserAndIncidents}
        />
      )}
    </>
  );
}

export default TicketListPage;
