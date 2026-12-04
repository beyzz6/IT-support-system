import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { HubConnectionBuilder, HttpTransportType, LogLevel } from "@microsoft/signalr";
import { notificationHubUrl, notificationRequest, NotificationsContext } from "../services/notifications";
import { getSessionToken, setSessionToken } from "../services/session";

const empty = { items: [], count: 0, loading: true, error: false, revision: 0 };

export default function NotificationProvider({ token, children }) {
  const [inbox, setInbox] = useState(empty);
  const [toast, setToast] = useState(null);
  const request = useRef(null);
  const latest = useRef(null);

  const refresh = useCallback(async (showToast = false) => {
    if (!token || getSessionToken() !== token) return;
    request.current?.abort();
    const controller = new AbortController();
    request.current = controller;
    const options = { signal: controller.signal };

    try {
      const [list, unread] = await Promise.all([
        notificationRequest(token, "GET", "", { ...options, params: { pageSize: 6 } }),
        notificationRequest(token, "GET", "/unread-count", options),
      ]);
      if (controller.signal.aborted || getSessionToken() !== token) return;
      const highId = latest.current;
      const incoming = highId === null ? null : list.items.find((item) => item.id > highId && !item.isRead);
      latest.current = Math.max(highId ?? 0, ...list.items.map((item) => item.id));
      if (showToast && incoming) setToast(incoming);
      setInbox((current) => ({
        items: list.items, count: unread.count, loading: false, error: false, revision: current.revision + 1,
      }));
    } catch {
      if (!controller.signal.aborted && getSessionToken() === token) {
        setInbox((current) => ({ ...current, items: [], count: 0, loading: false, error: true }));
      }
    }
  }, [token]);

  useEffect(() => {
    if (!token) return;
    let active = true;
    let retry;
    const connection = new HubConnectionBuilder()
      .withUrl(notificationHubUrl, {
        accessTokenFactory: () => getSessionToken() === token ? token : "",
        transport: HttpTransportType.WebSockets | HttpTransportType.LongPolling,
        withCredentials: false,
      })
      .configureLogging(LogLevel.None)
      .withAutomaticReconnect()
      .build();

    function schedule() {
      if (active && getSessionToken() === token) retry = setTimeout(connect, 5000);
    }
    async function connect() {
      if (!active || getSessionToken() !== token) return;
      try {
        await connection.start();
        if (active) await refresh();
      } catch {
        schedule();
      }
    }

    connection.on("NotificationsChanged", () => { if (active) void refresh(true); });
    connection.on("SessionInvalidated", () => {
      if (active && getSessionToken() === token) setSessionToken(null);
    });
    connection.onreconnected(() => { if (active) void refresh(); });
    connection.onclose(schedule);

    // Polling resynchronizes read state across tabs and recovers missed signals.
    const poll = setInterval(() => void refresh(), 30000);
    const controller = new AbortController();
    window.addEventListener("focus", () => void refresh(), { signal: controller.signal });
    void refresh();
    void connect();
    return () => {
      active = false;
      clearTimeout(retry);
      clearInterval(poll);
      controller.abort();
      request.current?.abort();
      void connection.stop().catch(() => {});
    };
  }, [refresh, token]);

  useEffect(() => {
    if (!toast) return;
    const timer = setTimeout(() => setToast(null), 6000);
    return () => clearTimeout(timer);
  }, [toast]);

  const markRead = useCallback(async (id) => {
    if (!token || getSessionToken() !== token) return;
    await notificationRequest(token, "PUT", id == null ? "/read-all" : `/${id}/read`);
    await refresh();
  }, [refresh, token]);
  const value = useMemo(() => ({ ...inbox, token, refresh, markRead }), [inbox, token, refresh, markRead]);

  return (
    <NotificationsContext.Provider value={value}>
      {children}
      {token && toast && (
        <div className="toast-container position-fixed bottom-0 end-0 p-3">
          <div className="toast show" role="status" aria-live="polite">
            <div className="toast-header">
              <strong className="me-auto">{toast.title}</strong>
              <button type="button" className="btn-close" aria-label="Dismiss notification" onClick={() => setToast(null)} />
            </div>
            <div className="toast-body">{toast.message}</div>
          </div>
        </div>
      )}
    </NotificationsContext.Provider>
  );
}
