import { useEffect, useRef, useState } from "react";
import api from "../services/api";
import AttachmentPicker, { AttachmentProgress } from "./AttachmentPicker";
import ConfirmDialog from "./ConfirmDialog";
import { LoadingState } from "./Feedback";
import { uploadAttachments } from "../services/attachments";

export default function IncidentAttachments({ incidentId, onChange }) {
  const base = `/Incident/${incidentId}/attachments`;
  const [items, setItems] = useState(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [revision, setRevision] = useState(0);
  const [files, setFiles] = useState([]);
  const [progress, setProgress] = useState(null);
  const [preview, setPreview] = useState(null);
  const [deleteItem, setDeleteItem] = useState(null);
  const request = useRef(null);

  useEffect(() => {
    const controller = new AbortController();
    api.get(base, { signal: controller.signal })
      .then(({ data }) => { if (!controller.signal.aborted) setItems(data); })
      .catch(() => { if (!controller.signal.aborted) setError("Unable to load attachments."); });
    return () => controller.abort();
  }, [base, revision]);

  useEffect(() => () => request.current?.abort(), []);
  useEffect(() => () => { if (preview) URL.revokeObjectURL(preview.url); }, [preview]);

  async function perform(action, fallback) {
    setBusy(true);
    setError("");
    const controller = new AbortController();
    request.current = controller;
    try {
      await action(controller.signal);
    } catch {
      if (!controller.signal.aborted) setError(fallback);
    } finally {
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  function upload(event) {
    event.preventDefault();
    void perform(async (signal) => {
      const failures = await uploadAttachments(incidentId, files, setProgress, signal);
      if (signal.aborted) return;
      setProgress(null);
      setFiles(failures.map(({ file }) => file));
      if (failures.length) setError(`${files.length - failures.length} of ${files.length} files uploaded. ${failures.map(({ file, message }) => `${file.name}: ${message}`).join(" ")}`);
      if (failures.length < files.length) {
        setRevision((n) => n + 1);
        onChange();
      }
    }, "Unable to upload the attachment.");
  }

  function showPreview(item) {
    setPreview(null);
    void perform(async (signal) => {
      const { data } = await api.get(`${base}/${item.id}/download`, { responseType: "blob", signal });
      if (!signal.aborted && ["image/png", "image/jpeg"].includes(data.type))
        setPreview({ name: item.originalFileName, url: URL.createObjectURL(data) });
    }, "Unable to preview the image.");
  }

  function download(item) {
    void perform(async (signal) => {
      const { data } = await api.get(`${base}/${item.id}/download`, { responseType: "blob", signal });
      if (signal.aborted) return;
      const url = URL.createObjectURL(data);
      const link = document.createElement("a");
      link.href = url;
      link.download = item.originalFileName;
      document.body.append(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(url), 30_000);
    }, "Unable to download the attachment.");
  }

  function remove(item) {
    setDeleteItem(null);
    void perform(async (signal) => {
      await api.delete(`${base}/${item.id}`, { signal });
      if (signal.aborted) return;
      setPreview(null);
      setRevision((n) => n + 1);
      onChange();
    }, "Unable to delete the attachment.");
  }

  return (
    <section aria-label="Incident attachments">
      <form onSubmit={upload} className="mb-3">
        <AttachmentPicker files={files} onFiles={setFiles} disabled={busy} />
        <AttachmentProgress progress={progress} />
        <button type="submit" className="btn btn-primary" disabled={busy || files.length === 0}>Upload</button>
      </form>
      {preview && <div className="border rounded p-2 mb-3">
        <img className="img-fluid" style={{ maxHeight: 300 }} src={preview.url} alt={`Preview of ${preview.name}`} />
        <button type="button" className="btn btn-sm btn-link" onClick={() => setPreview(null)}>Close preview</button>
      </div>}
      {error && <p className="alert alert-danger" role="alert">{error}</p>}
      {items === null && !error && <LoadingState>Loading attachments…</LoadingState>}
      {items?.length === 0 && <p className="text-muted">No attachments.</p>}
      {items?.length > 0 && (
        <ul className="list-group">
          {items.map((item) => (
            <li key={item.id} className="list-group-item d-flex flex-wrap align-items-center gap-2">
              <span className="flex-grow-1 text-break">
                {item.originalFileName}
                <span className="d-block small text-muted">{item.fileSize.toLocaleString()} bytes · {new Date(item.createdAt).toLocaleString()}</span>
              </span>
              {["image/png", "image/jpeg"].includes(item.contentType) && <button type="button"
                className="btn btn-sm btn-outline-secondary" disabled={busy} onClick={() => showPreview(item)}>Preview</button>}
              <button type="button" className="btn btn-sm btn-outline-primary" disabled={busy} onClick={() => download(item)}>Download</button>
              {item.canDelete && <button type="button" className="btn btn-sm btn-outline-danger" disabled={busy} onClick={() => setDeleteItem(item)}>Delete</button>}
            </li>
          ))}
        </ul>
      )}
      {deleteItem && <ConfirmDialog title="Delete attachment?" onCancel={() => setDeleteItem(null)} onConfirm={() => remove(deleteItem)}>
        {deleteItem.originalFileName} will be removed from this incident.
      </ConfirmDialog>}
    </section>
  );
}
