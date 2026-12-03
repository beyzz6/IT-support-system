export default function DashboardCard({ title, value, icon, tone = "info", subtitle, trend }) {
  return (
    <div className="col-12 col-sm-6 col-xl-3">
      <div className="card h-100 enterprise-card">
        <div className="metric-card-content">
          <div>
            <div className="metric-label">{title}</div>
            <div className="metric-value">{value}</div>
            {subtitle && <div className="metric-detail">{subtitle}</div>}
            {trend && <span className="semantic-badge tone-positive mt-2">{trend}</span>}
          </div>
          <div className="metric-icon-wrapper" data-tone={tone} aria-hidden="true">
            <i className={`bi ${icon}`} aria-hidden="true" />
          </div>
        </div>
      </div>
    </div>
  );
}
