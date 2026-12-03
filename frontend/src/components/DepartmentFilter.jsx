export default function DepartmentFilter({ id, value, onChange, departments }) {
  return (
    <div>
      <label className="form-label" htmlFor={id}>Department</label>
      <select id={id} className="form-select" value={value} onChange={(event) => onChange(event.target.value)}>
        <option value="">All departments</option>
        <option value="0">Unassigned</option>
        {departments.map((department) => <option key={department.id} value={department.id}>{department.name}</option>)}
      </select>
    </div>
  );
}
