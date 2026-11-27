import { useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import api from "../services/api";

function RegisterPage() {
  const navigate = useNavigate();

  const [formData, setFormData] = useState({
    fullName: "",
    email: "",
    password: "",
  });

  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [success, setSuccess] = useState("");

  const handleChange = (e) => {
    setFormData({
      ...formData,
      [e.target.name]: e.target.value,
    });
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setSuccess("");
    setLoading(true);

    try {
      await api.post("/Auth/register", {
        fullName: formData.fullName,
        email: formData.email,
        password: formData.password,
      });

      setSuccess("Account successfully created! Redirecting to sign in page...");

      setTimeout(() => {
        navigate("/login");
      }, 1500);
    } catch (err) {
      if (!err.response) {
        setError("Unable to connect to IT Incident authentication service.");
      } else if (err.response.status === 400 &&
        err.response.data === "An account with this email address already exists.") {
        setError("An account with this email address already exists.");
      } else {
        setError("An error occurred during account registration.");
      }
    } finally {
      setLoading(false);
    }
  };

  return (
    <div
      className="min-vh-100 d-flex align-items-center justify-content-center py-5 px-3"
      style={{
        background: "linear-gradient(135deg, #0f172a 0%, #1e293b 50%, #1e40af 100%)",
      }}
    >
      <div className="card enterprise-card border-0 shadow-lg" style={{ width: "440px", borderRadius: "20px" }}>
        <div className="card-body p-4 p-md-5">
          <div className="text-center mb-4">
            <div className="bg-primary text-white rounded-3 d-inline-flex p-3 mb-3 shadow">
              <i className="bi bi-person-plus-fill fs-2"></i>
            </div>
            <h3 className="fw-extrabold text-dark mb-1">Create Account</h3>
            <p className="text-muted small">Register for IT Incident Portal Access</p>
          </div>

          {error && (
            <div className="alert alert-danger py-2 px-3 small fw-medium" role="alert">
              <i className="bi bi-exclamation-triangle-fill me-1.5"></i>
              {error}
            </div>
          )}

          {success && (
            <div className="alert alert-success py-2 px-3 small fw-medium" role="alert">
              <i className="bi bi-check-circle-fill me-1.5"></i>
              {success}
            </div>
          )}

          <form onSubmit={handleSubmit}>
            <div className="mb-3">
              <label className="form-label fw-semibold text-dark small">Full Name</label>
              <div className="input-group">
                <span className="input-group-text bg-light text-muted border-end-0">
                  <i className="bi bi-person"></i>
                </span>
                <input
                  type="text"
                  name="fullName"
                  className="form-control bg-light border-start-0"
                  placeholder="John Doe"
                  value={formData.fullName}
                  onChange={handleChange}
                  required
                />
              </div>
            </div>

            <div className="mb-3">
              <label className="form-label fw-semibold text-dark small">Work Email Address</label>
              <div className="input-group">
                <span className="input-group-text bg-light text-muted border-end-0">
                  <i className="bi bi-envelope"></i>
                </span>
                <input
                  type="email"
                  name="email"
                  className="form-control bg-light border-start-0"
                  placeholder="john.doe@company.com"
                  value={formData.email}
                  onChange={handleChange}
                  required
                />
              </div>
            </div>

            <div className="mb-4">
              <label className="form-label fw-semibold text-dark small">Password</label>
              <div className="input-group">
                <span className="input-group-text bg-light text-muted border-end-0">
                  <i className="bi bi-lock"></i>
                </span>
                <input
                  type="password"
                  name="password"
                  className="form-control bg-light border-start-0"
                  placeholder="Min 6 characters"
                  value={formData.password}
                  onChange={handleChange}
                  required
                  minLength="6"
                />
              </div>
            </div>

            <button
              type="submit"
              className="btn btn-primary w-100 py-2.5 fw-bold shadow-sm rounded-3"
              disabled={loading}
            >
              {loading ? (
                <>
                  <span className="spinner-border spinner-border-sm me-2" role="status"></span>
                  Creating Account...
                </>
              ) : (
                "Create Account"
              )}
            </button>
          </form>

          <div className="text-center mt-4 pt-2 border-top">
            <span className="text-muted small">Already registered? </span>
            <Link to="/login" className="text-decoration-none fw-bold text-primary small ms-1">
              Sign In
            </Link>
          </div>
        </div>
      </div>
    </div>
  );
}

export default RegisterPage;
