import { useEffect, useId, useRef, useState } from "react";

function SelectedImage({ file }) {
  const image = useRef(null);
  useEffect(() => {
    const url = URL.createObjectURL(file);
    image.current.src = url;
    return () => URL.revokeObjectURL(url);
  }, [file]);
  return <img ref={image} alt={`Preview of ${file.name}`} className="rounded me-2"
    style={{ width: 48, height: 48, objectFit: "cover" }} />;
}

export function AttachmentProgress({ progress }) {
  if (!progress) return null;
  return (
    <div className="mb-3" role="status">
      <label className="d-block" htmlFor="attachment-upload-progress">
        Uploading {progress.index} of {progress.total} · {progress.name} · {progress.percent}%
      </label>
      <progress id="attachment-upload-progress" className="w-100" max="100" value={progress.percent} />
    </div>
  );
}

export default function AttachmentPicker({ files, onFiles, disabled = false }) {
  const id = useId();
  const [dragging, setDragging] = useState(false);
  const [limited, setLimited] = useState(false);

  function add(incoming) {
    const next = [...files, ...incoming];
    setLimited(next.length > 10);
    onFiles(next.slice(0, 10));
  }

  return (
    <div className={`border rounded p-3 mb-3 ${dragging ? "border-primary bg-light" : ""}`}
      onDragOver={(event) => { event.preventDefault(); if (!disabled) setDragging(true); }}
      onDragLeave={() => setDragging(false)}
      onDrop={(event) => {
        event.preventDefault();
        setDragging(false);
        if (!disabled) add(event.dataTransfer.files);
      }}>
      <label className="form-label fw-semibold" htmlFor={id}>Attach files or drop them here</label>
      <input id={id} type="file" name="file" className="form-control" multiple disabled={disabled}
        accept=".png,.jpg,.jpeg,.pdf,.txt,.log" aria-describedby={`${id}-limits`}
        onChange={(event) => { add(event.target.files); event.target.value = ""; }} />
      <div id={`${id}-limits`} className="form-text">PNG, JPG, PDF, TXT or LOG. 10 MiB per file, 10 files and 50 MiB per incident.</div>
      {limited && <p className="small text-danger mb-0" role="alert">Only the first 10 selected files were kept.</p>}
      {files.length > 0 && <ul className="list-unstyled mb-0 mt-2">
        {files.map((file, index) => <li className="d-flex align-items-center gap-2 mb-1" key={`${index}-${file.name}-${file.lastModified}`}>
          {["image/png", "image/jpeg"].includes(file.type) && /\.(png|jpe?g)$/i.test(file.name) &&
            file.size <= 10 * 1024 * 1024 && <SelectedImage file={file} />}
          <span className="text-break">{file.name}</span>
          <button type="button" className="btn btn-sm btn-link" disabled={disabled}
            onClick={() => onFiles(files.filter((_, position) => position !== index))}>Remove</button>
        </li>)}
      </ul>}
    </div>
  );
}
