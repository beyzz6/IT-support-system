import { useEffect, useRef, useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import api from "../services/api";
import Navbar from "../components/Navbar";
import AttachmentPicker, { AttachmentProgress } from "../components/AttachmentPicker";
import { uploadAttachments } from "../services/attachments";

function CreateTicketPage() {
  const navigate = useNavigate();
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState("");
  const [files, setFiles] = useState([]);
  const [progress, setProgress] = useState(null);
  const [createdId, setCreatedId] = useState(null);
  const request = useRef(null);
  useEffect(() => () => request.current?.abort(), []);

  const [incident, setIncident] = useState({
    title: "",
    description: "",
    category: "Software & Applications",
    priority: "P3 - Medium"
  });

  const handleChange = (e) => {
    setIncident({
      ...incident,
      [e.target.name]: e.target.value
    });
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    if (createdId || submitting) return;
    if (!incident.title.trim() || !incident.description.trim()) {
      setError("Please fill out all required incident details.");
      return;
    }

    setSubmitting(true);
    setError("");
    const controller = new AbortController();
    request.current = controller;

    try {
      const { data } = await api.post("/Incident", incident, { signal: controller.signal });
      if (controller.signal.aborted) return;
      if (files.length) {
        setCreatedId(data.id);
        const failures = await uploadAttachments(data.id, files, setProgress, controller.signal);
        if (controller.signal.aborted) return;
        setFiles(failures.map(({ file }) => file));
        if (failures.length) {
          setError(`Incident INC-${data.id} was created. ${files.length - failures.length} of ${files.length} files uploaded. ${failures.map(({ file, message }) => `${file.name}: ${message}`).join(" ")}`);
          return;
        }
      }
      navigate("/incidents");
    } catch (err) {
      if (!controller.signal.aborted) setError(err.response?.data?.message || "Failed to submit incident report.");
    } finally {
      if (!controller.signal.aborted) {
        setProgress(null);
        setSubmitting(false);
      }
    }
  };

  return (
    <>
      <Navbar />

      <main id="workspace-content" tabIndex={-1} className="workspace-page workspace-page-narrow">
        {/* Header Breadcrumb */}
        <div className="mb-4">
          <Link to="/incidents" className="text-decoration-none text-muted small fw-semibold">
            <i className="bi bi-arrow-left me-1" aria-hidden="true"></i> Back to Incidents Workspace
          </Link>
          <h2 className="fw-bold text-dark mt-1">
            <i className="bi bi-shield-plus me-2 text-primary" aria-hidden="true"></i>Report New IT Incident
          </h2>
          <p className="text-muted small mb-0">
            Submit a technical issue or service request to the IT Operations team.
          </p>
        </div>

        <div className="row g-4">
          {/* Main Incident Form */}
          <div className="col-lg-8">
            <div className="card enterprise-card p-4">
              {error && <div className="alert alert-danger py-2" role="alert">{error}
                {createdId && <Link className="alert-link d-block" to={`/incidents?incident=${createdId}`}>Open incident to retry the failed files</Link>}
              </div>}

              <form onSubmit={handleSubmit}>
                <div className="mb-3">
                  <label className="form-label" htmlFor="incident-title">
                    Incident Summary / Title <span className="text-danger">*</span>
                  </label>
                  <input
                    type="text"
                    id="incident-title"
                    className="form-control"
                    name="title"
                    placeholder="e.g. Cannot access corporate VPN server"
                    value={incident.title}
                    onChange={handleChange}
                    required
                  />
                </div>

                <div className="row g-3 mb-3">
                  <div className="col-md-6">
                    <label className="form-label" htmlFor="incident-form-category">Service Category</label>
                    <select
                      id="incident-form-category"
                      className="form-select"
                      name="category"
                      value={incident.category}
                      onChange={handleChange}
                    >
                      <option value="Software & Applications">Software & Applications</option>
                      <option value="Hardware & Equipment">Hardware & Equipment</option>
                      <option value="Network & Connectivity">Network & Connectivity</option>
                      <option value="Cloud & Infrastructure">Cloud & Infrastructure</option>
                      <option value="Security & Access">Security & Access</option>
                      <option value="Database & Storage">Database & Storage</option>
                    </select>
                  </div>

                  <div className="col-md-6">
                    <label className="form-label" htmlFor="incident-form-priority">Urgency / Severity Level</label>
                    <select
                      id="incident-form-priority"
                      className="form-select"
                      name="priority"
                      value={incident.priority}
                      onChange={handleChange}
                    >
                      <option value="P4 - Low">P4 - Low (Minor Request)</option>
                      <option value="P3 - Medium">P3 - Medium (Normal Service Impact)</option>
                      <option value="P2 - High">P2 - High (Major Business Impairment)</option>
                      <option value="P1 - Critical">P1 - Critical (Total Outage / Severe)</option>
                    </select>
                  </div>
                </div>

                <div className="mb-4">
                  <label className="form-label" htmlFor="incident-description">
                    Detailed Description <span className="text-danger">*</span>
                  </label>
                  <textarea
                    id="incident-description"
                    className="form-control"
                    name="description"
                    rows="6"
                    placeholder="Describe what happened, error codes observed, affected workstation or environment..."
                    value={incident.description}
                    onChange={handleChange}
                    required
                  ></textarea>
                </div>

                {(!createdId || submitting) && <AttachmentPicker files={files} onFiles={setFiles} disabled={submitting} />}
                <AttachmentProgress progress={progress} />
                <div className="d-flex align-items-center justify-content-end gap-2">
                  <Link to="/incidents" className="btn btn-light px-4 fw-semibold border">
                    Cancel
                  </Link>
                  <button
                    type="submit"
                    className="btn btn-primary px-4 fw-semibold shadow-sm"
                    disabled={submitting || Boolean(createdId)}
                  >
                    {submitting ? (
                      <>
                        <span className="spinner-border spinner-border-sm me-2" role="status"></span>
                        Submitting...
                      </>
                    ) : (
                      <>
                        <i className="bi bi-send me-1.5" aria-hidden="true"></i> Submit Incident
                      </>
                    )}
                  </button>
                </div>
              </form>
            </div>
          </div>

          {/* SLA Guidelines Sidecard */}
          <div className="col-lg-4">
            <div className="card enterprise-card p-4 bg-light">
              <h6 className="fw-bold text-dark mb-3">
                <i className="bi bi-info-circle-fill me-2 text-primary" aria-hidden="true"></i>Reporting Guidelines
              </h6>

              <ul className="list-unstyled d-flex flex-column gap-3 mb-0" style={{ fontSize: "0.85rem" }}>
                <li className="d-flex gap-2">
                  <i className="bi bi-shield-exclamation text-danger fs-5 lh-1" aria-hidden="true"></i>
                  <div>
                    <strong className="text-dark d-block">P1 Critical Emergencies</strong>
                    For urgent site outages or security breaches, notify the on-call team immediately after filing.
                  </div>
                </li>

                <li className="d-flex gap-2">
                  <i className="bi bi-clock-history text-primary fs-5 lh-1" aria-hidden="true"></i>
                  <div>
                    <strong className="text-dark d-block">Resolution SLAs</strong>
                    P1: &lt; 2 Hours | P2: &lt; 8 Hours | P3: &lt; 24 Hours | P4: &lt; 48 Hours.
                  </div>
                </li>

                <li className="d-flex gap-2">
                  <i className="bi bi-file-earmark-code text-secondary fs-5 lh-1" aria-hidden="true"></i>
                  <div>
                    <strong className="text-dark d-block">Helpful Information</strong>
                    Please specify device IP, app versions, or screenshot details when available.
                  </div>
                </li>
              </ul>
            </div>
          </div>
        </div>
      </main>
    </>
  );
}

export default CreateTicketPage;
