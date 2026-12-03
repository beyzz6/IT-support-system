import IncidentAttachments from "./IncidentAttachments";
import { SlaBadge, SlaDeadline, SlaDuration } from "./SlaStatus";
import { useCallback, useEffect, useState } from "react";
import api from "../services/api";

function IncidentDetailModal({ incidentId, user, onClose, onRefresh }) {
  const [incident, setIncident] = useState(null);
  const [loading, setLoading] = useState(true);
  const [technicians, setTechnicians] = useState([]);
  const [selectedTechId, setSelectedTechId] = useState("");
  const [selectedStatus, setSelectedStatus] = useState("");
  const [statusComment, setStatusComment] = useState("");
  const [comments, setComments] = useState([]);
  const [newComment, setNewComment] = useState("");
  const [submittingComment, setSubmittingComment] = useState(false);
  const [assigning, setAssigning] = useState(false);
  const [activeTab, setActiveTab] = useState("overview");

  const fetchIncidentDetails = useCallback((showLoading = true) => {
    if (showLoading) setLoading(true);
    api.get(`/Incident/${incidentId}`)
      .then(res => {
        setIncident(res.data);
        setSelectedStatus(res.data.status);
        if (res.data.assignedToId) {
          setSelectedTechId(res.data.assignedToId.toString());
        }
        setLoading(false);
      })
      .catch(err => {
        console.error("Error loading incident details:", err);
        setLoading(false);
      });
  }, [incidentId]);

  const fetchComments = useCallback(() => {
    api.get(`/Comment/${incidentId}`)
      .then(res => setComments(res.data))
      .catch(err => console.error("Error loading comments:", err));
  }, [incidentId]);

  useEffect(() => {
    if (!incidentId) return;

    const request = setTimeout(fetchIncidentDetails, 0);
    fetchComments();

    if (user?.role === "Admin") {
      api.get("/Incident/technicians")
        .then(res => setTechnicians(res.data))
        .catch(err => console.error("Error fetching technicians:", err));
    }
    return () => clearTimeout(request);
  }, [incidentId, fetchIncidentDetails, fetchComments, user?.role]);

  const handleAssignTechnician = async () => {
    if (!selectedTechId) return;
    setAssigning(true);
    try {
      await api.put(`/Incident/${incidentId}/assign`, { technicianId: parseInt(selectedTechId) });
      fetchIncidentDetails();
      if (onRefresh) onRefresh();
    } catch (err) {
      alert("Failed to assign technician: " + (err.response?.data || err.message));
    } finally {
      setAssigning(false);
    }
  };

  const handleUpdateStatus = async () => {
    if (!selectedStatus) return;
    try {
      await api.put(`/Incident/${incidentId}/status`, {
        status: selectedStatus,
        comment: statusComment
      });
      setStatusComment("");
      fetchIncidentDetails();
      if (onRefresh) onRefresh();
    } catch (err) {
      alert("Failed to update status: " + (err.response?.data?.message || err.message));
    }
  };

  const handleAddComment = async (e) => {
    e.preventDefault();
    if (!newComment.trim()) return;

    setSubmittingComment(true);
    try {
      await api.post(`/Comment/${incidentId}`, { content: newComment });
      setNewComment("");
      fetchComments();
      fetchIncidentDetails(); // update comments count & history
    } catch (err) {
      alert("Failed to post comment: " + (err.response?.data || err.message));
    } finally {
      setSubmittingComment(false);
    }
  };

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

  if (!incidentId) return null;

  return (
    <div className="modal fade show d-block" tabIndex="-1" style={{ backgroundColor: "rgba(15, 23, 42, 0.6)", backdropFilter: "blur(4px)" }}>
      <div className="modal-dialog modal-lg modal-dialog-centered modal-dialog-scrollable">
        <div className="modal-content border-0 shadow-lg rounded-4 overflow-hidden">
          
          {/* Modal Header */}
          <div className="modal-header bg-dark text-white px-4 py-3 border-0 d-flex justify-content-between align-items-center">
            <div>
              <div className="d-flex align-items-center gap-2 mb-1">
                <span className="badge bg-primary text-uppercase font-monospace">INC-{incidentId}</span>
                {incident && (
                  <>
                    <span className={`badge-status ${getStatusBadgeClass(incident.status)}`}>
                      <i className="bi bi-circle-fill" style={{ fontSize: "0.5rem" }}></i>
                      {incident.status}
                    </span>
                    <span className={`badge-priority ${getPriorityBadgeClass(incident.priority)}`}>
                      {incident.priority}
                    </span>
                  </>
                )}
              </div>
              <h5 className="modal-title fw-bold text-white fs-5 mb-0">
                {loading ? "Loading Incident..." : incident?.title}
              </h5>
            </div>
            <button type="button" className="btn-close btn-close-white" onClick={onClose}></button>
          </div>

          {/* Modal Body */}
          <div className="modal-body p-4">
            {loading ? (
              <div className="text-center py-5">
                <div className="spinner-border text-primary" role="status"></div>
                <p className="mt-2 text-muted">Retrieving incident data...</p>
              </div>
            ) : incident ? (
              <>
                <section className="border rounded-3 p-3 mb-4">
                  <h5 className="h6">Service Level Agreement <SlaBadge sla={incident.sla} /></h5>
                  <dl className="row small mb-0">
                    <dt className="col-sm-4">Target</dt><dd className="col-sm-8"><SlaDuration hours={incident.sla?.targetHours} /></dd>
                    <dt className="col-sm-4">Deadline</dt><dd className="col-sm-8"><SlaDeadline value={incident.sla?.deadlineUtc} /></dd>
                    <dt className="col-sm-4">Resolved at</dt><dd className="col-sm-8"><SlaDeadline value={incident.sla?.resolvedAtUtc} /></dd>
                    <dt className="col-sm-4">Elapsed</dt><dd className="col-sm-8"><SlaDuration hours={incident.sla?.elapsedHours} /></dd>
                    <dt className="col-sm-4">Remaining</dt><dd className="col-sm-8"><SlaDuration hours={incident.sla?.remainingHours} /></dd>
                    <dt className="col-sm-4">Breach duration</dt><dd className="col-sm-8"><SlaDuration hours={incident.sla?.breachHours} /></dd>
                  </dl>
                </section>
                {/* Navigation Tabs */}
                <ul className="nav nav-tabs mb-4 border-bottom">
                  <li className="nav-item">
                    <button
                      className={`nav-link fw-semibold ${activeTab === "overview" ? "active text-primary border-primary border-bottom-2" : "text-muted"}`}
                      onClick={() => setActiveTab("overview")}
                    >
                      <i className="bi bi-file-earmark-text me-1.5"></i>Overview
                    </button>
                  </li>
                  <li className="nav-item">
                    <button
                      className={`nav-link fw-semibold ${activeTab === "timeline" ? "active text-primary border-primary border-bottom-2" : "text-muted"}`}
                      onClick={() => setActiveTab("timeline")}
                    >
                      <i className="bi bi-clock-history me-1.5"></i>Audit Log ({incident.histories?.length || 0})
                    </button>
                  </li>
                  <li className="nav-item">
                    <button
                      className={`nav-link fw-semibold ${activeTab === "comments" ? "active text-primary border-primary border-bottom-2" : "text-muted"}`}
                      onClick={() => setActiveTab("comments")}
                    >
                      <i className="bi bi-chat-left-text me-1.5"></i>Comments ({comments.length})
                    </button>
                  </li>
                  <li className="nav-item">
                    <button type="button"
                      className={`nav-link fw-semibold ${activeTab === "attachments" ? "active text-primary border-primary border-bottom-2" : "text-muted"}`}
                      onClick={() => setActiveTab("attachments")}>
                      <i className="bi bi-paperclip me-1" aria-hidden="true" />Attachments
                    </button>
                  </li>
                </ul>

                {activeTab === "attachments" && <IncidentAttachments incidentId={incidentId} onChange={() => fetchIncidentDetails(false)} />}

                {/* TAB 1: OVERVIEW */}
                {activeTab === "overview" && (
                  <div className="row g-4">
                    <div className="col-lg-7">
                      <div className="bg-light p-3.5 rounded-3 border mb-3">
                        <h6 className="fw-bold text-uppercase text-muted" style={{ fontSize: "0.75rem", letterSpacing: "0.5px" }}>
                          Description
                        </h6>
                        <p className="mb-0 text-dark" style={{ whiteSpace: "pre-line", fontSize: "0.95rem" }}>
                          {incident.description}
                        </p>
                      </div>

                      {/* Admin/Tech Workflow Actions */}
                      {(user?.role === "Admin" || user?.role === "Technician") && (
                        <div className="card enterprise-card p-3 mb-3 border-primary bg-primary bg-opacity-10">
                          <h6 className="fw-bold text-primary mb-3">
                            <i className="bi bi-gear-fill me-2"></i>Incident Operations & Status Control
                          </h6>

                          {/* Admin Assign Tech */}
                          {user?.role === "Admin" && (
                            <div className="mb-3">
                              <label className="form-label small fw-semibold text-muted">Assign Technician</label>
                              <div className="input-group">
                                <select
                                  className="form-select form-select-sm"
                                  value={selectedTechId}
                                  onChange={(e) => setSelectedTechId(e.target.value)}
                                >
                                  <option value="">-- Select Technician --</option>
                                  {technicians.map((t) => (
                                    <option key={t.id} value={t.id}>
                                      {t.fullName} ({t.email})
                                    </option>
                                  ))}
                                </select>
                                <button
                                  className="btn btn-primary btn-sm fw-semibold"
                                  onClick={handleAssignTechnician}
                                  disabled={assigning || !selectedTechId}
                                >
                                  {assigning ? "Assigning..." : "Assign"}
                                </button>
                              </div>
                            </div>
                          )}

                          {/* Status Transition Selector */}
                          <div>
                            <label className="form-label small fw-semibold text-muted">Update Status</label>
                            <div className="d-flex gap-2 mb-2">
                              <select
                                className="form-select form-select-sm"
                                value={selectedStatus}
                                onChange={(e) => setSelectedStatus(e.target.value)}
                              >
                                <option value="New">New</option>
                                <option value="In Progress">In Progress</option>
                                <option value="Pending">Pending</option>
                                <option value="Resolved">Resolved</option>
                                <option value="Closed">Closed</option>
                              </select>
                              <button className="btn btn-dark btn-sm fw-semibold px-3" onClick={handleUpdateStatus}>
                                Update
                              </button>
                            </div>
                            <input
                              type="text"
                              className="form-control form-control-sm"
                              placeholder="Optional resolution or status note..."
                              value={statusComment}
                              onChange={(e) => setStatusComment(e.target.value)}
                            />
                          </div>
                        </div>
                      )}
                    </div>

                    {/* Metadata Column */}
                    <div className="col-lg-5">
                      <div className="card border-0 bg-light p-3 rounded-3">
                        <h6 className="fw-bold text-uppercase text-muted mb-3" style={{ fontSize: "0.75rem", letterSpacing: "0.5px" }}>
                          Incident Metadata
                        </h6>

                        <div className="d-flex flex-column gap-2.5" style={{ fontSize: "0.88rem" }}>
                          <div className="d-flex justify-content-between border-bottom pb-2">
                            <span className="text-muted">Category:</span>
                            <span className="category-pill fw-semibold">{incident.category}</span>
                          </div>
                          <div className="d-flex justify-content-between gap-2">
                            <span className="text-muted">Department</span>
                            <span className="fw-semibold text-break">{incident.departmentName ?? "Unassigned"}</span>
                          </div>

                          <div className="d-flex justify-content-between border-bottom pb-2">
                            <span className="text-muted">Reported By:</span>
                            <span className="fw-semibold text-dark">{incident.createdBy}</span>
                          </div>

                          <div className="d-flex justify-content-between border-bottom pb-2">
                            <span className="text-muted">Reporter Email:</span>
                            <span className="text-muted text-break">{incident.createdByEmail || "N/A"}</span>
                          </div>

                          <div className="d-flex justify-content-between border-bottom pb-2">
                            <span className="text-muted">Assigned Technician:</span>
                            <span className="fw-semibold text-primary">
                              {incident.assignedTo ? (
                                <span><i className="bi bi-person-check me-1"></i>{incident.assignedTo}</span>
                              ) : (
                                <span className="badge bg-secondary">Unassigned</span>
                              )}
                            </span>
                          </div>

                          <div className="d-flex justify-content-between border-bottom pb-2">
                            <span className="text-muted">Created Date:</span>
                            <span className="text-dark">{new Date(incident.createdAt).toLocaleString()}</span>
                          </div>

                        </div>
                      </div>
                    </div>
                  </div>
                )}

                {/* TAB 2: AUDIT LOG TIMELINE */}
                {activeTab === "timeline" && (
                  <div>
                    <h6 className="fw-bold text-muted mb-3">
                      <i className="bi bi-shield-check me-2 text-primary"></i>Audit Trail & Event History
                    </h6>
                    {incident.histories && incident.histories.length > 0 ? (
                      <div className="timeline">
                        {incident.histories.map((item) => (
                          <div className="timeline-item" key={item.id}>
                            <div className="timeline-dot"></div>
                            <div className="timeline-content">
                              <div className="d-flex justify-content-between align-items-center mb-1">
                                <span className="fw-bold text-dark">{item.userFullName}</span>
                                <span className="text-muted" style={{ fontSize: "0.75rem" }}>
                                  {new Date(item.createdAt).toLocaleString()}
                                </span>
                              </div>
                              <p className="mb-0 text-secondary">{item.action}</p>
                            </div>
                          </div>
                        ))}
                      </div>
                    ) : (
                      <p className="text-muted italic py-3">No activity history recorded yet.</p>
                    )}
                  </div>
                )}

                {/* TAB 3: LIVE COMMENTS */}
                {activeTab === "comments" && (
                  <div>
                    <h6 className="fw-bold text-muted mb-3">
                      <i className="bi bi-chat-dots me-2 text-primary"></i>Work Notes & Resolution Comments
                    </h6>

                    <div className="comments-stream mb-4" style={{ maxHeight: "300px", overflowY: "auto" }}>
                      {comments.length === 0 ? (
                        <div className="text-center py-4 text-muted bg-light rounded-3">
                          <i className="bi bi-chat-square-dots fs-3 d-block mb-1 opacity-50"></i>
                          No comments posted yet.
                        </div>
                      ) : (
                        comments.map((c) => (
                          <div key={c.id} className="comment-bubble">
                            <div className="d-flex justify-content-between align-items-center mb-1">
                              <div className="d-flex align-items-center gap-2">
                                <span className="fw-bold text-dark">{c.userName}</span>
                                <span className="badge bg-secondary px-1.5" style={{ fontSize: "0.65rem" }}>
                                  {c.userRole}
                                </span>
                              </div>
                              <span className="text-muted" style={{ fontSize: "0.75rem" }}>
                                {new Date(c.createdAt).toLocaleString()}
                              </span>
                            </div>
                            <p className="mb-0 text-dark" style={{ whiteSpace: "pre-line" }}>
                              {c.content}
                            </p>
                          </div>
                        ))
                      )}
                    </div>

                    {/* New Comment Input */}
                    <form onSubmit={handleAddComment}>
                      <div className="mb-2">
                        <textarea
                          className="form-control"
                          rows="2"
                          placeholder="Type your comment or update note here..."
                          value={newComment}
                          onChange={(e) => setNewComment(e.target.value)}
                        ></textarea>
                      </div>
                      <div className="d-flex justify-content-end">
                        <button
                          type="submit"
                          className="btn btn-primary btn-sm px-4 fw-semibold"
                          disabled={submittingComment || !newComment.trim()}
                        >
                          {submittingComment ? "Posting..." : "Post Comment"}
                        </button>
                      </div>
                    </form>
                  </div>
                )}
              </>
            ) : null}
          </div>

          {/* Modal Footer */}
          <div className="modal-footer bg-light px-4 py-2.5 border-top">
            <button type="button" className="btn btn-secondary btn-sm px-4 fw-semibold" onClick={onClose}>
              Close
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

export default IncidentDetailModal;

