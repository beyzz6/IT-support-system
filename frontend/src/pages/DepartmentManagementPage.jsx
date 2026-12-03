import { useEffect, useState } from "react";
import DashboardCard from "../components/DashboardCard";
import Navbar from "../components/Navbar";
import { EmptyState, LoadingState, StatusToast } from "../components/Feedback";
import api from "../services/api";

const empty = { id: null, name: "", description: "" };
const percent = (value) => value == null ? "N/A" : `${value}%`;

export default function DepartmentManagementPage() {
  const [data, setData] = useState(null);
  const [draft, setDraft] = useState(empty);
  const [search, setSearch] = useState("");
  const [status, setStatus] = useState("");
  const [userId, setUserId] = useState("");
  const [departmentId, setDepartmentId] = useState("");
  const [memberFilter, setMemberFilter] = useState("");
  const [pending, setPending] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [revision, setRevision] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    const options = { signal: controller.signal };
    Promise.all([api.get("/Department", options), api.get("/Department/statistics", options), api.get("/User", options)])
      .then(([departments, stats, users]) => setData({ departments: departments.data, stats: stats.data, users: users.data }))
      .catch(() => {
        if (!controller.signal.aborted) setError("Unable to load department management data.");
      });
    return () => controller.abort();
  }, [revision]);

  async function save(action, conflictMessage, onSuccess) {
    setPending(true);
    setError("");
    setNotice("");
    try {
      await action();
      onSuccess?.();
      setNotice("Department change saved.");
      setRevision((value) => value + 1);
    } catch (requestError) {
      const code = requestError.response?.status;
      setError(code === 409 ? conflictMessage : "Unable to save the department change. Check the form and try again.");
    } finally {
      setPending(false);
    }
  }

  function saveDepartment(event) {
    event.preventDefault();
    const details = { name: draft.name, description: draft.description };
    save(() => draft.id ? api.put(`/Department/${draft.id}`, details) : api.post("/Department", details),
      "A department with that name already exists.", () => setDraft(empty));
  }

  function assignUser(event) {
    event.preventDefault();
    save(() => api.put(`/Department/users/${userId}`, { departmentId: departmentId ? Number(departmentId) : null }),
      "Inactive departments cannot accept new assignments.");
  }

  const departments = data?.departments ?? [];
  const stats = data?.stats ?? [];
  const users = data?.users ?? [];
  const visible = departments.filter((department) =>
    department.name.toLowerCase().includes(search.trim().toLowerCase()) &&
    (!status || department.isActive === (status === "active")));
  const maxIncidents = Math.max(1, ...stats.map((row) => row.totalIncidents));
  const usersInDepartment = users.filter((user) =>
    !memberFilter || (user.departmentId ?? 0) === Number(memberFilter));

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page">
        <div className="d-flex justify-content-between align-items-center mb-3">
          <h1 className="h3 fw-bold mb-0">Departments</h1>
          <button className="btn btn-outline-secondary" disabled={pending} onClick={() => {
            setError("");
            setRevision((value) => value + 1);
          }}>Refresh</button>
        </div>
        {error && <div className="alert alert-danger" role="alert">{error}</div>}
        {notice && <StatusToast onClose={() => setNotice("")}>{notice}</StatusToast>}
        {!data && !error && <LoadingState skeleton>Loading departments…</LoadingState>}
        {data && <>
          <div className="row g-3">
            <DashboardCard title="Departments" value={departments.length} icon="bi-building" tone="info" />
            <DashboardCard title="Active Departments" value={departments.filter((d) => d.isActive).length} icon="bi-check-circle" tone="positive" />
            <DashboardCard title="Assigned Users" value={users.filter((u) => u.departmentId != null).length} icon="bi-people" tone="info" />
            <DashboardCard title="Total Incidents" value={stats.reduce((sum, d) => sum + d.totalIncidents, 0)} icon="bi-ticket" tone="warning" />
          </div>
          <div className="row g-3 mb-4">
            <div className="col-lg-6">
              <form className="card enterprise-card p-3 h-100" onSubmit={saveDepartment}>
                <h2 className="h5">{draft.id ? "Edit Department" : "Create Department"}</h2>
                <label className="form-label" htmlFor="department-name">Name</label>
                <input id="department-name" className="form-control mb-3" required maxLength={100} value={draft.name}
                  onChange={(event) => setDraft({ ...draft, name: event.target.value })} />
                <label className="form-label" htmlFor="department-description">Description</label>
                <textarea id="department-description" className="form-control mb-3" maxLength={500} value={draft.description}
                  onChange={(event) => setDraft({ ...draft, description: event.target.value })} />
                <div className="d-flex gap-2">
                  <button className="btn btn-primary" disabled={pending || !draft.name.trim()}>{draft.id ? "Save changes" : "Create department"}</button>
                  {draft.id && <button type="button" className="btn btn-outline-secondary" onClick={() => setDraft(empty)}>Cancel</button>}
                </div>
              </form>
            </div>
            <div className="col-lg-6">
              <form className="card enterprise-card p-3 h-100" onSubmit={assignUser}>
                <h2 className="h5">Assign User</h2>
                <label className="form-label" htmlFor="department-user">User</label>
                <select id="department-user" className="form-select mb-3" required value={userId} onChange={(event) => {
                  setUserId(event.target.value);
                  const user = users.find((entry) => entry.id === Number(event.target.value));
                  setDepartmentId(user?.departmentId == null ? "" : String(user.departmentId));
                }}>
                  <option value="">Select a user</option>
                  {users.map((user) => <option key={user.id} value={user.id}>{user.fullName} ({user.email})</option>)}
                </select>
                <label className="form-label" htmlFor="department-assignment">Department</label>
                <select id="department-assignment" className="form-select mb-3" value={departmentId}
                  onChange={(event) => setDepartmentId(event.target.value)}>
                  <option value="">Unassigned</option>
                  {departments.filter((d) => d.isActive || String(d.id) === departmentId).map((d) =>
                    <option key={d.id} value={d.id} disabled={!d.isActive}>{d.name}{d.isActive ? "" : " (Inactive)"}</option>)}
                </select>
                <button className="btn btn-primary align-self-start" disabled={pending || !userId}>Save assignment</button>
              </form>
            </div>
          </div>
          <section className="card enterprise-card p-3 mb-4">
            <h2 className="h5">Department List</h2>
            <div className="d-flex flex-wrap gap-3 mb-3">
              <div><label className="form-label" htmlFor="department-search">Search departments</label>
                <input id="department-search" type="search" className="form-control" value={search} onChange={(event) => setSearch(event.target.value)} /></div>
              <div><label className="form-label" htmlFor="department-state">Status</label>
                <select id="department-state" className="form-select" value={status} onChange={(event) => setStatus(event.target.value)}>
                  <option value="">All statuses</option><option value="active">Active</option><option value="inactive">Inactive</option>
                </select></div>
            </div>
            {visible.length === 0 ? <EmptyState>No departments match the current filters.</EmptyState> :
              <div className="table-responsive" tabIndex={0} role="region" aria-label="Department data"><table className="table table-hover align-middle">
                <thead><tr><th>Name</th><th>Description</th><th>Status</th><th>Actions</th></tr></thead>
                <tbody>{visible.map((department) => <tr key={department.id}>
                  <th scope="row">{department.name}</th><td className="text-break">{department.description || "—"}</td>
                  <td>{department.isActive ? "Active" : "Inactive"}</td>
                  <td><div className="d-flex gap-2">
                    <button className="btn btn-outline-primary btn-sm" disabled={pending} onClick={() => setDraft({ ...department, description: department.description ?? "" })}>Edit</button>
                    <button className="btn btn-outline-secondary btn-sm" disabled={pending} onClick={() => save(
                      () => api.put(`/Department/${department.id}/active`, { isActive: !department.isActive }),
                      "Unable to change this department’s status.")}>{department.isActive ? "Deactivate" : "Activate"}</button>
                  </div></td>
                </tr>)}</tbody>
              </table></div>}
            <div className="mt-3">
              <label className="form-label" htmlFor="department-members">View users by department</label>
              <select id="department-members" className="form-select w-auto mb-2" value={memberFilter} onChange={(event) => setMemberFilter(event.target.value)}>
                <option value="">All users</option><option value="0">Unassigned</option>
                {departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
              </select>
              {usersInDepartment.length > 0 ? <ul className="list-unstyled mb-0">
                {usersInDepartment.map((user) => <li key={user.id}>{user.fullName} · {user.role} · {user.departmentName ?? "Unassigned"}</li>)}
              </ul> : <p className="text-muted mb-0">No users match this department.</p>}
            </div>
          </section>
          <section className="card enterprise-card p-3 mb-4">
            <h2 className="h5">Incidents by Department</h2>
            <ul className="list-unstyled mb-0">
              {stats.map((row) => <li key={row.departmentId ?? 0} className="mb-2">
                <div className="d-flex justify-content-between gap-2"><span>{row.name}</span><span>{row.totalIncidents}</span></div>
                <div className="progress" aria-hidden="true"><div className="progress-bar" style={{ width: `${100 * row.totalIncidents / maxIncidents}%` }} /></div>
              </li>)}
            </ul>
          </section>
          <section className="card enterprise-card p-3">
            <h2 className="h5">Performance and SLA</h2>
            <p className="text-muted small">Incidents use the department recorded at creation. User counts use current assignments.</p>
            <div className="table-responsive" tabIndex={0} role="region" aria-label="Department data"><table className="table table-hover align-middle">
              <thead><tr>{["Department", "Users", "Incidents", "Open", "Resolved", "Critical", "Resolution rate", "Avg. resolution", "SLA compliance"]
                .map((label) => <th key={label} scope="col">{label}</th>)}</tr></thead>
              <tbody>{stats.map((row) => <tr key={row.departmentId ?? 0}>
                <th scope="row">{row.name}</th><td>{row.totalUsers}</td><td>{row.totalIncidents}</td><td>{row.openIncidents}</td>
                <td>{row.resolvedIncidents}</td><td>{row.criticalIncidents}</td><td>{percent(row.resolutionRate)}</td>
                <td>{row.averageResolutionHours == null ? "N/A" : `${row.averageResolutionHours} h`}</td><td>{percent(row.slaComplianceRate)}</td>
              </tr>)}</tbody>
            </table></div>
          </section>
        </>}
      </main>
    </>
  );
}
