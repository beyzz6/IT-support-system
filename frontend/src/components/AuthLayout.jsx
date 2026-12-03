import ThemeToggle from "./ThemeToggle";

export default function AuthLayout({ title, description, children }) {
  return (
    <main className="auth-shell">
      <div className="auth-art">
        <div className="auth-art-content">
          <span className="workspace-brand-mark"><i className="bi bi-shield-check" aria-hidden="true" /></span>
          <h2>IT Incident Center</h2>
          <p>Report incidents and track their resolution.</p>
        </div>
      </div>
      <div className="auth-form-area">
        <div className="auth-theme"><ThemeToggle /></div>
        <section className="card enterprise-card auth-card" aria-labelledby="auth-title">
          <div className="card-body p-4 p-md-5">
            <h1 id="auth-title">{title}</h1>
            <p className="text-muted mb-4">{description}</p>
            {children}
          </div>
        </section>
      </div>
    </main>
  );
}
