import { useId } from "react";
import AppDialog from "./AppDialog";

export default function ConfirmDialog({ title, children, onCancel, onConfirm }) {
  const titleId = useId();
  return (
    <AppDialog titleId={titleId} className="confirm-dialog" onClose={onCancel}>
      <div className="p-4">
        <h2 id={titleId} className="h5 mb-2">{title}</h2>
        <p className="text-muted mb-4 text-break">{children}</p>
        <div className="d-flex flex-wrap justify-content-end gap-2">
          <button type="button" className="btn btn-outline-secondary" onClick={onCancel}>Cancel</button>
          <button type="button" className="btn btn-danger" onClick={onConfirm}>Delete</button>
        </div>
      </div>
    </AppDialog>
  );
}
