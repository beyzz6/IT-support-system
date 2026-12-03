export function LoadingState({ children, skeleton = false }) {
  return (
    <div className={skeleton ? "loading-state enterprise-card" : "loading-state"} role="status">
      <span className="spinner-border spinner-border-sm text-primary me-2" aria-hidden="true" />
      {children}
      {skeleton && <div className="mt-3 d-grid gap-3" aria-hidden="true">
        <span className="skeleton-line w-75" />
        <span className="skeleton-line w-50" />
        <span className="skeleton-line w-100" />
      </div>}
    </div>
  );
}

export function EmptyState({ children }) {
  return (
    <div className="empty-state">
      <i className="bi bi-inbox" aria-hidden="true" />
      <div>{children}</div>
    </div>
  );
}

export function StatusToast({ children, onClose }) {
  return (
    <div className="toast-container position-fixed bottom-0 end-0 p-3 workspace-toast">
      <div className="toast show" role="status">
        <div className="d-flex align-items-center">
          <div className="toast-body"><i className="bi bi-check-circle me-2" aria-hidden="true" />{children}</div>
          <button type="button" className="btn-close me-3 ms-auto" aria-label="Dismiss notification" onClick={onClose} />
        </div>
      </div>
    </div>
  );
}
