import { useEffect, useRef, useState } from "react";
import { Link, useLocation } from "react-router-dom";
import { useNotifications } from "../services/notifications";
import NotificationItems from "./NotificationItems";

export default function NotificationBell() {
  const { items, count, loading, error, refresh, markRead } = useNotifications();
  const location = useLocation();
  const [openAt, setOpenAt] = useState(null);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);
  const root = useRef(null);
  const open = openAt === location.key;

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    document.addEventListener("pointerdown", (event) => {
      if (!root.current?.contains(event.target)) setOpenAt(null);
    }, { signal: controller.signal });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape") {
        setOpenAt(null);
        root.current?.querySelector("button")?.focus();
      }
    }, { signal: controller.signal });
    return () => controller.abort();
  }, [open]);

  async function read(id) {
    setBusy(true);
    setFailed(false);
    try { await markRead(id); }
    catch { setFailed(true); }
    finally { setBusy(false); }
  }

  return (
    <div ref={root} className="dropdown me-3">
      <button type="button" className="btn btn-outline-light position-relative" aria-expanded={open}
        aria-controls="notification-dropdown" aria-label={`Notifications, ${count} unread`}
        onClick={() => {
          setOpenAt(open ? null : location.key);
          if (!open) void refresh();
        }}>
        <i className="bi bi-bell" aria-hidden="true" />
        {count > 0 && <span className="badge bg-danger ms-1">{count > 99 ? "99+" : count}</span>}
      </button>
      {open && (
        <div id="notification-dropdown" className="dropdown-menu dropdown-menu-end show shadow p-0"
          style={{ width: "min(22rem, 90vw)", maxHeight: "70vh", overflowY: "auto" }}>
          <div className="d-flex justify-content-between align-items-center p-3 border-bottom">
            <strong>Notifications</strong>
            <button type="button" className="btn btn-sm btn-link" disabled={!count || busy} onClick={() => read()}>
              Mark all as read
            </button>
          </div>
          {loading && <p className="p-3 mb-0" role="status">Loading notifications…</p>}
          {(error || failed) && <p className="p-3 mb-0 text-danger" role="alert">Unable to update notifications.</p>}
          {!loading && !error && items.length === 0 && <p className="p-3 mb-0">No notifications yet.</p>}
          <NotificationItems items={items} busy={busy} onRead={read} />
          <Link className="d-block p-3 border-top" to="/notifications" onClick={() => setOpenAt(null)}>View all notifications</Link>
        </div>
      )}
    </div>
  );
}
