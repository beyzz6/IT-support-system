import { useEffect, useState } from "react";
import Navbar from "../components/Navbar";
import { EmptyState, LoadingState } from "../components/Feedback";
import NotificationItems from "../components/NotificationItems";
import { notificationRequest, useNotifications } from "../services/notifications";

export default function NotificationsPage() {
  const { token, count, revision, markRead } = useNotifications();
  const [page, setPage] = useState(1);
  const [filter, setFilter] = useState("");
  const [result, setResult] = useState(null);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const viewKey = `${page}:${filter}:${attempt}`;
  const view = result?.key === viewKey ? result : null;

  useEffect(() => {
    const controller = new AbortController();
    const params = { page, pageSize: 20, ...(filter === "" ? {} : { isRead: filter }) };
    notificationRequest(token, "GET", "", { params, signal: controller.signal })
      .then((data) => {
        if (!controller.signal.aborted) setResult({ key: viewKey, data });
      })
      .catch(() => {
        if (!controller.signal.aborted) setResult({ key: viewKey, error: true });
      });
    return () => controller.abort();
  }, [token, page, filter, revision, viewKey]);

  async function read(id) {
    setFailed(false);
    setBusy(true);
    try { await markRead(id); }
    catch { setFailed(true); }
    finally { setBusy(false); }
  }

  return (
    <>
      <Navbar />
      <main id="workspace-content" tabIndex={-1} className="workspace-page workspace-page-narrow">
        <div className="d-flex flex-wrap gap-3 justify-content-between align-items-center mb-3">
          <h1 className="h3 mb-0">Notifications</h1>
          <button type="button" className="btn btn-outline-primary" onClick={() => read()} disabled={!count || busy}>
            Mark all as read
          </button>
        </div>
        <label className="form-label" htmlFor="notification-filter">Read status</label>
        <select id="notification-filter" className="form-select w-auto mb-3" value={filter}
          onChange={(event) => { setFilter(event.target.value); setPage(1); }}>
          <option value="">All</option><option value="false">Unread</option><option value="true">Read</option>
        </select>
        {!view && <LoadingState skeleton>Loading notifications…</LoadingState>}
        {failed && <p className="alert alert-danger" role="alert">Unable to update notifications.</p>}
        {view?.error && (
          <div className="alert alert-danger" role="alert">
            Unable to load notifications.
            <button type="button" className="btn btn-sm btn-link" onClick={() => setAttempt((n) => n + 1)}>Retry</button>
          </div>
        )}
        {view?.data && (
          <>
            {view.data.items.length ? (
              <div className="card enterprise-card">
                <NotificationItems items={view.data.items} onRead={read} busy={busy} />
              </div>
            ) : <EmptyState>No notifications match this filter.</EmptyState>}
            <nav className="d-flex align-items-center gap-3 mt-3" aria-label="Notification pages">
              <button type="button" className="btn btn-outline-secondary" disabled={page === 1}
                onClick={() => setPage(page - 1)}>Previous</button>
              <span>Page {page}</span>
              <button type="button" className="btn btn-outline-secondary" disabled={!view.data.hasMore}
                onClick={() => setPage(page + 1)}>Next</button>
            </nav>
          </>
        )}
      </main>
    </>
  );
}
