import { useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import api from "../services/api";

const roles = ["Admin", "Technician", "Employee"];

function UserManagementPage() {
  const [users, setUsers] = useState([]);
  const [loading, setLoading] = useState(true);
  const [savingUserId, setSavingUserId] = useState(null);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  useEffect(() => {
    const controller = new AbortController();

    api.get("/User", { signal: controller.signal })
      .then(({ data }) => setUsers(data))
      .catch((requestError) => {
        if (controller.signal.aborted) return;

        setError(requestError.response?.status === 403
          ? "Only administrators can manage users."
          : "Unable to load users.");
      })
      .finally(() => {
        if (!controller.signal.aborted) setLoading(false);
      });

    return () => controller.abort();
  }, []);

  async function updateRole(id, role) {
    setSavingUserId(id);
    setError("");
    setNotice("");

    try {
      const { data } = await api.put(`/User/${id}/role`, { role });
      setUsers((currentUsers) => currentUsers.map((user) =>
        user.id === id ? { ...user, role: data.role } : user
      ));
      setNotice("User role updated successfully.");
    } catch (requestError) {
      const response = requestError.response;
      if (response?.status === 403) {
        setError("Only administrators can manage users.");
      } else if (response?.status === 409) {
        setError("Reassign this user's tickets first.");
      } else if (response?.status === 400) {
        setError("Select a valid role. You cannot change your own role.");
      } else {
        setError("Unable to update the user role.");
      }
    } finally {
      setSavingUserId(null);
    }
  }

  return (
    <>
      <Navbar />
      <main className="container-fluid px-4 py-4">
        <h1 className="h3 fw-bold mb-4">User Management</h1>
        {error && <div className="alert alert-danger" role="alert">{error}</div>}
        {notice && <div className="alert alert-success" role="status">{notice}</div>}
        {loading && <p className="text-muted" role="status">Loading users...</p>}
        {!loading && !error && users.length === 0 && <p className="text-muted">No users found.</p>}
        {users.length > 0 && (
          <div className="card shadow-sm border-0 rounded-3">
            <div className="table-responsive">
              <table className="table table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th scope="col">Name</th>
                    <th scope="col">Email</th>
                    <th scope="col">Role</th>
                  </tr>
                </thead>
                <tbody>
                  {users.map((user) => (
                    <tr key={user.id}>
                      <td>{user.fullName}</td>
                      <td>{user.email}</td>
                      <td>
                        <select
                          className="form-select form-select-sm w-auto"
                          aria-label={`Role for ${user.email}`}
                          value={user.role}
                          disabled={savingUserId !== null}
                          onChange={(event) => updateRole(user.id, event.target.value)}
                        >
                          {roles.map((role) => <option key={role}>{role}</option>)}
                        </select>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        )}
      </main>
    </>
  );
}

export default UserManagementPage;
