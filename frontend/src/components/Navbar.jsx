
import { Link, useNavigate, useLocation } from "react-router-dom";
import { useEffect, useState } from "react";
import api from "../services/api";
import NotificationBell from "./NotificationBell";
import { getSessionToken, setSessionToken } from "../services/session";

function Navbar() {
  const navigate = useNavigate();
  const location = useLocation();
  const [user, setUser] = useState(null);

  useEffect(() => {
    const token = getSessionToken();
    const controller = new AbortController();
    api
      .get("/Incident/me", { signal: controller.signal })
      .then((response) => {
        if (!controller.signal.aborted && getSessionToken() === token) setUser(response.data);
      })
      .catch((error) => {
        if (!controller.signal.aborted && error.response?.status === 401 && getSessionToken() === token) {
          setSessionToken(null);
          navigate("/login", { replace: true });
        }
      });
    return () => controller.abort();
  }, [navigate]);

  const logout = () => {
    setSessionToken(null);
    navigate("/login");
  };

  const isActive = (path) => location.pathname === path;

  return (
    <nav className="navbar navbar-expand-lg navbar-dark navbar-enterprise py-2 sticky-top">
      <div className="container-fluid px-4">

        <Link
          className="navbar-brand d-flex align-items-center gap-2 fw-bold text-white fs-5"
          to="/dashboard"
        >
          <div className="bg-primary rounded-3 px-2 py-1 text-white shadow-sm d-flex align-items-center justify-content-center">
            <i className="bi bi-shield-lock-fill fs-5"></i>
          </div>

          <span>IT Incident Center</span>
        </Link>

        <button
          className="navbar-toggler border-0"
          type="button"
          data-bs-toggle="collapse"
          data-bs-target="#navbarMain"
          aria-controls="navbarMain"
          aria-expanded="false"
          aria-label="Toggle navigation"
        >
          <span className="navbar-toggler-icon"></span>
        </button>

        <div className="collapse navbar-collapse" id="navbarMain">

          <ul className="navbar-nav me-auto mb-2 mb-lg-0 ms-lg-4 gap-1">

            {/* DASHBOARD */}
            <li className="nav-item">
              <Link
                className={`nav-link px-3 rounded-3 fw-semibold ${
                  isActive("/dashboard")
                    ? "active bg-white bg-opacity-10 text-white"
                    : "text-white-50"
                }`}
                to="/dashboard"
              >
                <i className="bi bi-speedometer2 me-2"></i>
                Dashboard
              </Link>
            </li>

            {/* INCIDENTS */}
            <li className="nav-item">
              <Link
                className={`nav-link px-3 rounded-3 fw-semibold ${
                  isActive("/incidents") || isActive("/tickets")
                    ? "active bg-white bg-opacity-10 text-white"
                    : "text-white-50"
                }`}
                to="/incidents"
              >
                <i className="bi bi-kanban me-2"></i>

                {user?.role === "Employee"
                  ? "My Incidents"
                  : "Incidents Workspace"}
              </Link>
            </li>

            {/* REPORT INCIDENT */}
            <li className="nav-item">
              <Link
                className={`nav-link px-3 rounded-3 fw-semibold ${
                  isActive("/create-incident") ||
                  isActive("/create-ticket")
                    ? "active bg-white bg-opacity-10 text-white"
                    : "text-white-50"
                }`}
                to="/create-incident"
              >
                <i className="bi bi-plus-circle-fill me-2 text-primary"></i>
                Report Incident
              </Link>
            </li>

            {/* ADMIN USER MANAGEMENT */}
            {user?.role === "Admin" && (
              <li className="nav-item">
                <Link
                  className={`nav-link px-3 rounded-3 fw-semibold ${
                    isActive("/users")
                      ? "active bg-white bg-opacity-10 text-white"
                      : "text-white-50"
                  }`}
                  to="/users"
                >
                  <i className="bi bi-people-fill me-2"></i>
                  Users
                </Link>
              </li>
            )}

            {user?.role === "Admin" && (
              <li className="nav-item">
                <Link
                  className={`nav-link px-3 rounded-3 fw-semibold ${
                    isActive("/analytics")
                      ? "active bg-white bg-opacity-10 text-white"
                      : "text-white-50"
                  }`}
                  to="/analytics"
                >
                  <i className="bi bi-bar-chart-line me-2"></i>
                  Analytics
                </Link>
              </li>
            )}
            {user?.role === "Admin" && (
              <li className="nav-item">
                <Link className={`nav-link px-3 rounded-3 fw-semibold ${isActive("/sla")
                  ? "active bg-white bg-opacity-10 text-white" : "text-white-50"}`} to="/sla">
                  <i className="bi bi-stopwatch me-2" aria-hidden="true"></i>SLA Management
                </Link>
              </li>
            )}
            {user?.role === "Admin" && (
              <li className="nav-item">
                <Link className={`nav-link px-3 rounded-3 fw-semibold ${isActive("/reports")
                  ? "active bg-white bg-opacity-10 text-white" : "text-white-50"}`} to="/reports">
                  <i className="bi bi-bar-chart-line me-2" aria-hidden="true" />Reports
                </Link>
              </li>
            )}
            {user?.role === "Admin" && (
              <li className="nav-item">
                <Link className={`nav-link px-3 rounded-3 fw-semibold ${isActive("/departments")
                  ? "active bg-white bg-opacity-10 text-white" : "text-white-50"}`} to="/departments">
                  <i className="bi bi-building me-2" aria-hidden="true" />Departments
                </Link>
              </li>
            )}
          </ul>

          {/* USER PROFILE */}
          <NotificationBell />
          <div className="d-flex align-items-center gap-3">

            {user && (
              <div className="d-flex align-items-center gap-2 bg-white bg-opacity-10 px-3 py-1.5 rounded-pill border border-white border-opacity-10 text-white">

                <div
                  className="bg-primary text-white rounded-circle d-flex align-items-center justify-content-center fw-bold"
                  style={{
                    width: 28,
                    height: 28,
                    fontSize: "0.8rem",
                  }}
                >
                  {(user.fullName || user.email || "U")
                    .charAt(0)
                    .toUpperCase()}
                </div>

                <div className="d-flex flex-column text-start">

                  <span
                    className="fw-semibold lh-1"
                    style={{ fontSize: "0.85rem" }}
                  >
                    {user.fullName || user.email}
                  </span>

                  <span
                    className="badge bg-primary text-uppercase px-1.5 mt-0.5"
                    style={{ fontSize: "0.62rem" }}
                  >
                    {user.role}
                  </span>

                </div>
              </div>
            )}

            {/* LOGOUT */}
            <button
              onClick={logout}
              className="btn btn-outline-light btn-sm rounded-pill px-3 fw-medium d-flex align-items-center gap-1.5"
              title="Sign Out"
            >
              <i className="bi bi-box-arrow-right"></i>
              <span>Sign Out</span>
            </button>

          </div>
        </div>
      </div>
    </nav>
  );
}

export default Navbar;
