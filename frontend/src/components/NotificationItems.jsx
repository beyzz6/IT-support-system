import { Link } from "react-router-dom";

const icons = {
  TicketCreated: "bi-ticket-perforated",
  TicketAssigned: "bi-person-check",
  TicketReassigned: "bi-person-gear",
  CommentAdded: "bi-chat-left-text",
  AttachmentUploaded: "bi-paperclip",
  StatusChanged: "bi-arrow-repeat",
  TicketResolved: "bi-check-circle",
  TicketReopened: "bi-arrow-counterclockwise",
  SlaAtRisk: "bi-exclamation-triangle text-warning",
  SlaBreached: "bi-alarm text-danger",
};

export default function NotificationItems({ items, onRead, busy }) {
  return (
    <ul className="list-group list-group-flush">
      {items.map((item) => (
        <li key={item.id} className="list-group-item d-flex gap-2 align-items-start">
          <i className={`bi ${icons[item.type] ?? "bi-bell"}`} aria-hidden="true" />
          <div className="flex-grow-1">
            <div className={item.isRead ? "" : "fw-bold"}>{item.title}</div>
            <div className="small">{item.message}</div>
            <time className="small text-muted d-block" dateTime={item.createdAt}>
              {new Date(item.createdAt).toLocaleString()}
            </time>
            {item.ticketId != null && (
              <Link className="small" to={`/tickets?incident=${item.ticketId}`}>View incident</Link>
            )}
          </div>
          {!item.isRead && (
            <button type="button" className="btn btn-sm btn-outline-secondary" disabled={busy}
              onClick={() => onRead(item.id)} aria-label={`Mark ${item.title} as read`}>
              <i className="bi bi-check2" aria-hidden="true" />
            </button>
          )}
        </li>
      ))}
    </ul>
  );
}
