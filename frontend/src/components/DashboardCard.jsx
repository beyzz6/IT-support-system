function DashboardCard({ title, value, icon, color, subtitle, trend }) {
  return (
    <div className="col-12 col-sm-6 col-lg-3 mb-4">
      <div className="card h-100 enterprise-card p-3">
        <div className="card-body p-2 d-flex justify-content-between align-items-center">
          <div>
            <span className="text-uppercase text-muted fw-bold" style={{ fontSize: "0.75rem", letterSpacing: "0.5px" }}>
              {title}
            </span>
            <h2 className="fw-extrabold my-1 display-6" style={{ color: "#0f172a", fontWeight: 800 }}>
              {value}
            </h2>
            {subtitle && (
              <span className="text-muted fw-medium" style={{ fontSize: "0.78rem" }}>
                {subtitle}
              </span>
            )}
            {trend && (
              <div className="mt-1">
                <span className="badge bg-success bg-opacity-10 text-success fw-semibold" style={{ fontSize: "0.7rem" }}>
                  <i className="bi bi-graph-up-arrow me-1"></i>
                  {trend}
                </span>
              </div>
            )}
          </div>

          <div
            className="metric-icon-wrapper shadow-sm"
            style={{
              background: color,
              color: "#ffffff"
            }}
          >
            <i className={`bi ${icon}`}></i>
          </div>
        </div>
      </div>
    </div>
  );
}

export default DashboardCard;