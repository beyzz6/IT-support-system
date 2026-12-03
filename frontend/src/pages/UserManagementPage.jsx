import { useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import { EmptyState, LoadingState, StatusToast } from "../components/Feedback";
import useDepartments from "../services/useDepartments";
import api from "../services/api";

const roles = ["Admin", "Technician", "Employee"];

function UserManagementPage() {
  const departments = useDepartments();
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

  async function assignDepartment(id, value) {
    const departmentId = value ? Number(value) : null;
    setSavingUserId(id);
    setError("");
    setNotice("");
    try {
      await api.put(`/Department/users/${id}`, { departmentId });
      const departmentName = departments.find((department) => department.id === departmentId)?.name;
      setUsers((current) => current.map((user) => user.id === id ? { ...user, departmentId, departmentName } : user));
      setNotice("User department updated successfully.");
    } catch (requestError) {
      setError(requestError.response?.status === 409
        ? "Inactive departments cannot accept new assignments."
        : "Unable to update the user department.");
    } finally {
      setSavingUserId(null);
    }
  }

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <h1 className="h3 fw-bold mb-4">User Management</h1>
        {error && <div className="alert alert-danger" role="alert">{error}</div>}
        {notice && <StatusToast onClose={() => setNotice("")}>{notice}</StatusToast>}
        {loading && <LoadingState skeleton>Loading users…</LoadingState>}
        {!loading && !error && users.length === 0 && <EmptyState>No users found.</EmptyState>}
        {users.length > 0 && (
          <div className="card shadow-sm border-0 rounded-3">
            <div className="table-responsive" tabIndex={0} role="region" aria-label="Users">
              <table className="table table-hover align-middle mb-0">
                <thead className="table-light">
                  <tr>
                    <th scope="col">Name</th>
                    <th scope="col">Email</th>
                    <th scope="col">Role</th>
                    <th scope="col">Department</th>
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
                      <td>
                        <select className="form-select form-select-sm w-auto" aria-label={`Department for ${user.email}`}
                          value={user.departmentId ?? ""} disabled={savingUserId !== null}
                          onChange={(event) => assignDepartment(user.id, event.target.value)}>
                          <option value="">Unassigned</option>
                          {!departments.some((department) => department.id === user.departmentId) && user.departmentId != null &&
                            <option value={user.departmentId} disabled>{user.departmentName}</option>}
                          {departments.filter((d) => d.isActive || d.id === user.departmentId).map((department) =>
                            <option key={department.id} value={department.id} disabled={!department.isActive}>
                              {department.name}{department.isActive ? "" : " (Inactive)"}
                            </option>)}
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
