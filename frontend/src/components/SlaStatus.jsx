const badgeColors = {
  "Within SLA": "text-bg-primary",
  "At Risk": "text-bg-warning",
  Breached: "text-bg-danger",
  "SLA Met": "text-bg-success",
  "SLA Missed": "text-bg-danger",
};

export function SlaBadge({ sla }) {
  const status = sla?.status ?? "Unknown";
  return <span className={`badge ${badgeColors[status] ?? "text-bg-secondary"}`}>{status}</span>;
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
