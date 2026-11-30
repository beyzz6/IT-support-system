import { useEffect, useState } from "react";
import { Navigate } from "react-router-dom";
import api from "../services/api";
import { getSessionToken, setSessionToken } from "../services/session";

function RoleGuard({ requiredRole, token, children }) {
  const [access, setAccess] = useState("checking");

  useEffect(() => {
    const controller = new AbortController();
    api.get("/Incident/me", { signal: controller.signal })
      .then(({ data }) => setAccess(data.role === requiredRole ? "allowed" : "denied"))
      .catch((error) => {
        if (controller.signal.aborted) return;

        if (error.response?.status === 401) {
          if (getSessionToken() === token) setSessionToken(null);
          setAccess("sign-in");
        } else {
          setAccess(error.response?.status === 403 ? "denied" : "unavailable");
        }
      });

    return () => controller.abort();
  }, [requiredRole, token]);

  if (access === "allowed") return children;
  if (access === "denied") return <Navigate to="/dashboard" replace />;
  if (access === "sign-in") return <Navigate to="/login" replace />;
  if (access === "unavailable") {
    return <div className="alert alert-danger m-4" role="alert">Unable to verify access. Reload to try again.</div>;
  }

  return <p className="text-muted m-4" role="status">Verifying access...</p>;
}

function ProtectedRoute({ children, requiredRole }) {
  const token = getSessionToken();

  if (!token) {
    return <Navigate to="/login" />;
  }

  return requiredRole
    ? <RoleGuard key={token} requiredRole={requiredRole} token={token}>{children}</RoleGuard>
    : children;
}

export default ProtectedRoute;
