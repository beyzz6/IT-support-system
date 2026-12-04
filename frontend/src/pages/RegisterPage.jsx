import { useState } from "react";
import { useNavigate, Link } from "react-router-dom";
import AuthLayout from "../components/AuthLayout";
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
      } else if (err.response.status === 429) {
        setError("Too many registration attempts. Wait a minute and try again.");
      } else if (err.response.status === 400 || err.response.status === 409) {
        setError("Unable to register with the provided information. Check your details and password length.");
      } else {
        setError("An error occurred during account registration.");
      }
    } finally {
      setLoading(false);
    }
  };

  return (
    <AuthLayout title="Create account" description="Register with your work email to access the service desk.">
      {error && (
        <div className="alert alert-danger py-2 px-3 small fw-medium" role="alert">
          <i className="bi bi-exclamation-triangle-fill me-2" aria-hidden="true"></i>
          {error}
        </div>
      )}

      {success && (
        <div className="alert alert-success py-2 px-3 small fw-medium" role="alert">
          <i className="bi bi-check-circle-fill me-2" aria-hidden="true"></i>
          {success}
        </div>
      )}

      <form onSubmit={handleSubmit}>
        <div className="mb-3">
          <label className="form-label fw-semibold text-dark small" htmlFor="register-name">Full Name</label>
          <div className="input-group">
            <span className="input-group-text bg-light text-muted border-end-0">
              <i className="bi bi-person" aria-hidden="true"></i>
            </span>
            <input
              type="text"
              name="fullName" id="register-name" autoComplete="name"
              className="form-control bg-light border-start-0"
              placeholder="John Doe"
              value={formData.fullName}
              onChange={handleChange}
              required
            />
          </div>
        </div>

        <div className="mb-3">
          <label className="form-label fw-semibold text-dark small" htmlFor="register-email">Work Email Address</label>
          <div className="input-group">
            <span className="input-group-text bg-light text-muted border-end-0">
              <i className="bi bi-envelope" aria-hidden="true"></i>
            </span>
            <input
              type="email"
              name="email" id="register-email" autoComplete="email"
              className="form-control bg-light border-start-0"
              placeholder="john.doe@company.com"
              value={formData.email}
              onChange={handleChange}
              required
            />
          </div>
        </div>

        <div className="mb-4">
          <label className="form-label fw-semibold text-dark small" htmlFor="register-password">Password</label>
          <div className="input-group">
            <span className="input-group-text bg-light text-muted border-end-0">
              <i className="bi bi-lock" aria-hidden="true"></i>
            </span>
            <input
              type="password"
              name="password" id="register-password" autoComplete="new-password"
              className="form-control bg-light border-start-0"
                  placeholder="At least 12 characters"
              value={formData.password}
              onChange={handleChange}
              required
                  minLength="12"
                  maxLength="72"
            />
          </div>
        </div>

        <button
          type="submit"
          className="btn btn-primary w-100 py-2 fw-bold shadow-sm rounded-3"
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
    </AuthLayout>
  );
}

export default RegisterPage;
