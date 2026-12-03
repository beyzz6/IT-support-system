import { incidentPriorityTone, incidentStatusTone, matchesIncident } from "../services/incidentPresentation";
import { SlaBadge } from "../components/SlaStatus";
import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router-dom";
import api from "../services/api";
import Navbar from "../components/Navbar";
import IncidentDetailModal from "../components/IncidentDetailModal";
import ConfirmDialog from "../components/ConfirmDialog";
import { EmptyState, LoadingState, StatusToast } from "../components/Feedback";

function TicketListPage() {
  const [incidents, setIncidents] = useState([]);
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);
  const [selectedIncidentId, setSelectedIncidentId] = useState(null);
  const [deleteId, setDeleteId] = useState(null);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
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
    setError("");
    try {
      const userRes = await api.get("/Incident/me");
      setUser(userRes.data);

      const res = await api.get("/Incident");
      setIncidents(res.data);
    } catch {
      setError("Unable to load incidents. Try refreshing.");
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    const request = setTimeout(fetchUserAndIncidents, 0);
    return () => clearTimeout(request);
  }, []);

  const handleDelete = async (id) => {
    setDeleteId(null);
    setError("");
    try {
      await api.delete(`/Incident/${id}`);
      setNotice("Incident deleted.");
      fetchUserAndIncidents();
    } catch {
      setError("Unable to delete the incident. Refresh and try again.");
    }
  };

  const categories = [...new Set(incidents.map((incident) => incident.category).filter(Boolean))].sort();

  const filteredIncidents = incidents.filter((inc) => {
    if (statusFilter && inc.status?.toLowerCase() !== statusFilter.toLowerCase()) return false;
    if (priorityFilter && !inc.priority?.toLowerCase().includes(priorityFilter.toLowerCase())) return false;
    if (categoryFilter && inc.category?.toLowerCase() !== categoryFilter.toLowerCase()) return false;
    return matchesIncident(inc, searchQuery);
  });

  return (
    <>
      <Navbar />

      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        {/* Top Header */}
        <div className="d-flex flex-column flex-md-row justify-content-between align-items-md-center mb-4 pb-2 border-bottom">
          <div>
            <h1 className="workspace-title mb-1">
              <i className="bi bi-kanban me-2 text-primary" aria-hidden="true"></i>Incidents Workspace
            </h1>
            <p className="text-muted mb-0 small">
              Comprehensive registry of reported IT issues, SLAs, and technical assignments.
            </p>
          </div>

          <div className="d-flex align-items-center gap-2 mt-3 mt-md-0">
            <button className="btn btn-outline-secondary btn-sm rounded-pill px-3 fw-semibold" onClick={fetchUserAndIncidents}>
              <i className="bi bi-arrow-clockwise me-1" aria-hidden="true"></i> Refresh List
            </button>
            <Link to="/create-incident" className="btn btn-primary btn-sm rounded-pill px-3.5 fw-semibold shadow-sm">
              <i className="bi bi-plus-lg me-1" aria-hidden="true"></i> Report Incident
            </Link>
          </div>
        </div>

        {/* Filters Toolbar */}
        <div className="card enterprise-card p-3 mb-4">
          <div className="row g-3 align-items-center">
            {/* Search Input */}
            <div className="col-12 col-md-4">
              <label className="form-label small mb-1" htmlFor="incident-search">Search incidents</label>
              <div className="input-group input-group-sm">
                <span className="input-group-text bg-light border-end-0">
                  <i className="bi bi-search text-muted" aria-hidden="true"></i>
                </span>
                <input
                  id="incident-search"
                  type="search"
                  className="form-control bg-light border-start-0"
                  placeholder="Title, INC ID, reporter..."
                  value={searchQuery}
                  onChange={(e) => setSearchQuery(e.target.value)}
                />
              </div>
            </div>

            {/* Status Filter */}
            <div className="col-6 col-md-2">
              <label className="form-label small mb-1" htmlFor="incident-status">Status</label>
              <select
                id="incident-status"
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
              <label className="form-label small mb-1" htmlFor="incident-priority">Priority</label>
              <select
                id="incident-priority"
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
              <label className="form-label small mb-1" htmlFor="incident-category">Category</label>
              <select
                id="incident-category"
                className="form-select form-select-sm bg-light"
                value={categoryFilter}
                onChange={(e) => setCategoryFilter(e.target.value)}
              >
                <option value="">All Categories</option>
                {categories.map((category) => <option key={category}>{category}</option>)}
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

        {error && <p className="alert alert-danger" role="alert">{error}</p>}
        <div className="card enterprise-card p-4">
          <div className="d-flex justify-content-between align-items-center mb-3">
            <span className="text-muted fw-semibold" style={{ fontSize: "0.88rem" }}>
              Displaying <strong className="text-dark">{filteredIncidents.length}</strong> incidents
            </span>
          </div>

          {loading ? (
            <LoadingState skeleton>Loading incidents…</LoadingState>
          ) : filteredIncidents.length === 0 ? (
            <EmptyState>No matching incidents. Try clearing filters or reporting a new incident.</EmptyState>
          ) : (
            <div className="table-responsive" tabIndex={0} role="region" aria-label="Incident results">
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
                      <td><SlaBadge sla={inc.sla} /></td>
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
                      <td>
                        <span className="text-muted" style={{ fontSize: "0.8rem" }}>
                          {new Date(inc.createdAt).toLocaleDateString()}
                        </span>
                      </td>
                      <td className="text-end" onClick={(e) => e.stopPropagation()}>
                        <div className="d-flex align-items-center justify-content-end gap-2">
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
                              aria-label={`Delete incident INC-${inc.id}`}
                              onClick={() => setDeleteId(inc.id)}
                            >
                              <i className="bi bi-trash" aria-hidden="true"></i>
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
      </main>
      {notice && <StatusToast onClose={() => setNotice("")}>{notice}</StatusToast>}
      {deleteId && <ConfirmDialog title={`Delete incident INC-${deleteId}?`}
        onCancel={() => setDeleteId(null)} onConfirm={() => handleDelete(deleteId)}>
        This permanently removes the incident and its associated records.
      </ConfirmDialog>}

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
