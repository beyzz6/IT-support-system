import { useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import api from "../services/api";
import { setSessionToken } from "../services/session";

function LoginPage() {
  const navigate = useNavigate();

  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");
    setLoading(true);

    try {
      const response = await api.post("/Auth/login", {
        email,
        password,
      });

      setSessionToken(response.data.token);
      navigate("/dashboard");
    } catch (err) {
      const status = err.response?.status;

      if (!status) {
        setError("Unable to connect to IT Incident authentication service.");
      } else if (status === 400 || status === 401) {
        setError("Invalid email address or password.");
      } else {
        setError("The authentication service could not complete sign-in. Please try again.");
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
      <div className="card enterprise-card border-0 shadow-lg" style={{ width: "420px", borderRadius: "20px" }}>
        <div className="card-body p-4 p-md-5">
          <div className="text-center mb-4">
            <div className="bg-primary text-white rounded-3 d-inline-flex p-3 mb-3 shadow">
              <i className="bi bi-shield-lock-fill fs-2"></i>
            </div>
            <h3 className="fw-extrabold text-dark mb-1">IT Incident Center</h3>
            <p className="text-muted small">Sign in to your Operations Account</p>
          </div>

          {error && (
            <div className="alert alert-danger py-2 px-3 small fw-medium" role="alert">
              <i className="bi bi-exclamation-triangle-fill me-1.5"></i>
              {error}
            </div>
          )}

          <form onSubmit={handleSubmit}>
            <div className="mb-3">
              <label className="form-label fw-semibold text-dark small">Email Address</label>
              <div className="input-group">
                <span className="input-group-text bg-light text-muted border-end-0">
                  <i className="bi bi-envelope"></i>
                </span>
                <input
                  type="email"
                  className="form-control bg-light border-start-0"
                  placeholder="name@company.com"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  required
                />
              </div>
            </div>

            <div className="mb-4">
              <div className="d-flex justify-content-between align-items-center mb-1">
                <label className="form-label fw-semibold text-dark small mb-0">Password</label>
              </div>
              <div className="input-group">
                <span className="input-group-text bg-light text-muted border-end-0">
                  <i className="bi bi-lock"></i>
                </span>
                <input
                  type="password"
                  className="form-control bg-light border-start-0"
                  placeholder="••••••••"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  required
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
                  Signing In...
                </>
              ) : (
                "Sign In"
              )}
            </button>
          </form>

          <div className="text-center mt-4 pt-2 border-top">
            <span className="text-muted small">Don't have an account? </span>
            <Link to="/register" className="text-decoration-none fw-bold text-primary small ms-1">
              Create Account
            </Link>
          </div>
        </div>
      </div>
    </div>
  );
}

export default LoginPage;
