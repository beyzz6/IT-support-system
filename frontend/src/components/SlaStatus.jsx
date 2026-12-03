const badgeColors = {
  "Within SLA": "tone-info",
  "At Risk": "tone-warning",
  Breached: "tone-danger",
  "SLA Met": "tone-positive",
  "SLA Missed": "tone-danger",
};

export function SlaBadge({ sla }) {
  const status = sla?.status ?? "Unknown";
  return <span className={`semantic-badge ${badgeColors[status] ?? ""}`}>{status}</span>;
}

export function SlaDeadline({ value }) {
  return value ? <time dateTime={value}>{value.slice(0, 16).replace("T", " ")} UTC</time> : "N/A";
}

export function SlaDuration({ hours }) {
  if (hours == null) return "N/A";
  const minutes = Math.floor(hours * 60);
  return `${Math.floor(minutes / 60)}h ${minutes % 60}m`;
}

export function SlaCountdown({ sla }) {
  if (!sla?.deadlineUtc || sla.status === "Unknown") return "N/A";
  if (sla.status === "SLA Met" || sla.status === "SLA Missed") return <SlaDuration hours={sla.remainingHours} />;
  return sla.status === "Breached"
    ? <><SlaDuration hours={sla.breachHours} /> overdue</>
    : <><SlaDuration hours={sla.remainingHours} /> left</>;
}
