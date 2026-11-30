import api from "./api";

export async function uploadAttachments(incidentId, files, onProgress, signal) {
  const failures = [];
  for (const [index, file] of files.entries()) {
    if (signal?.aborted) break;
    const report = (percent) => onProgress({ index: index + 1, total: files.length, name: file.name, percent });
    report(0);
    const data = new FormData();
    data.append("file", file);
    try {
      await api.post(`/Incident/${incidentId}/attachments`, data, {
        signal,
        onUploadProgress: ({ loaded, total }) => { if (total) report(Math.min(99, Math.round(loaded * 100 / total))); },
      });
      report(100);
    } catch (error) {
      if (signal?.aborted) break;
      failures.push({ file, message: error.response?.data?.message ||
        (error.response?.status === 413 ? "The file exceeds the upload size limit." : "Upload failed.") });
    }
  }
  return failures;
}
