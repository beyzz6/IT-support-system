const legacyStatuses = {
  bekliyor: "new",
  "devam ediyor": "in-progress",
  "tamamlandı": "resolved",
};

export function incidentStatusTone(value) {
  const key = value?.trim().toLowerCase();
  return legacyStatuses[key] ?? (key?.replaceAll(" ", "-") || "new");
}

export function incidentPriorityTone(value) {
  const key = value?.trim().toLowerCase() ?? "";
  if (key.startsWith("p1") || key.includes("critical") || key.includes("yüksek")) return "p1-critical";
  if (key.startsWith("p2") || key.includes("high")) return "p2-high";
  if (key.startsWith("p3") || key.includes("medium") || key.includes("orta")) return "p3-medium";
  return "p4-low";
}

export function matchesIncident(incident, search) {
  const query = search.trim().toLowerCase();
  if (!query) return true;
  if (/^inc-\d+$/.test(query)) return incident.id?.toString() === query.slice(4);
  return [incident.title, incident.description, incident.id, incident.createdBy, incident.assignedTo,
    incident.departmentName].some((part) => String(part ?? "").toLowerCase().includes(query));
}
