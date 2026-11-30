const statuses = {
  within: "Within SLA",
  risk: "At Risk",
  breached: "Breached",
  met: "SLA Met",
  missed: "SLA Missed",
  unknown: "Unknown",
};

export const slaStatuses = Object.values(statuses);

export function liveSla(sla, now) {
  if (!sla?.atRiskFromUtc || !sla.deadlineUtc) return sla;

  const deadline = Date.parse(sla.deadlineUtc);
  const remaining = (deadline - now) / 3600000;
  return {
    ...sla,
    status: now > deadline ? statuses.breached : now >= Date.parse(sla.atRiskFromUtc) ? statuses.risk : statuses.within,
    elapsedHours: Math.max(sla.targetHours - remaining, 0),
    remainingHours: Math.max(remaining, 0),
    breachHours: Math.max(-remaining, 0),
  };
}

function complianceRate(met, missed) {
  const total = met + missed;
  if (!total) return null;
  const scaled = 1000 * met;
  const whole = Math.floor(scaled / total);
  const remainder = scaled % total;
  // Match the API's midpoint-to-even rounding at one decimal place.
  return (whole + Number(2 * remainder > total || (2 * remainder === total && whole % 2 === 1))) / 10;
}

export function liveSlaReport(rows, filter, now) {
  const incidents = rows.map((row) => ({ ...row, sla: liveSla(row.sla, now) }))
    .filter((row) => !filter || row.sla.status === filter);
  const counts = new Map();
  const grouped = new Map();
  const atRisk = [];
  const breached = [];
  for (const row of incidents) {
    const status = row.sla.status;
    counts.set(status, (counts.get(status) ?? 0) + 1);
    if (!grouped.has(row.priority)) grouped.set(row.priority, { met: 0, missed: 0 });
    const outcome = grouped.get(row.priority);
    if (status === statuses.met) outcome.met++;
    if (status === statuses.missed) outcome.missed++;
    if (status === statuses.risk) atRisk.push(row);
    if (status === statuses.breached) breached.push(row);
  }
  const slaMet = counts.get(statuses.met) ?? 0;
  const slaMissed = counts.get(statuses.missed) ?? 0;
  const unknown = counts.get(statuses.unknown) ?? 0;
  return {
    incidents, atRisk, breached, slaMet, slaMissed, unknown,
    totalEvaluated: incidents.length - unknown,
    withinSla: counts.get(statuses.within) ?? 0,
    complianceRate: complianceRate(slaMet, slaMissed),
    priorityCompliance: [...grouped].sort(([a], [b]) => a.localeCompare(b)).map(([priority, { met, missed }]) => ({
      priority, complianceRate: complianceRate(met, missed),
    })),
  };
}
