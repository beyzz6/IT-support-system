using ITSupportAPI.Models;

namespace ITSupportAPI.Services;

public sealed record SlaEvaluation(string Status, int? TargetHours, DateTime? DeadlineUtc,
    DateTime? ResolvedAtUtc, double? ElapsedHours, double? RemainingHours, double? BreachHours,
    DateTime? AtRiskFromUtc, DateTime EvaluatedAtUtc);

public static class SlaService
{
    public const string Within = "Within SLA";
    public const string AtRisk = "At Risk";
    public const string Breached = "Breached";
    public const string Met = "SLA Met";
    public const string Missed = "SLA Missed";
    public const string Unknown = "Unknown";

    public static int? TargetHours(string? priority) => Ticket.NormalizePriority(priority) switch
    {
        "P1 - Critical" => 4,
        "P2 - High" => 8,
        "P3 - Medium" => 24,
        "P4 - Low" => 72,
        _ => null
    };

    public static SlaEvaluation Evaluate(DateTime createdAt, DateTime? resolvedAt, string status,
        int? targetHours, DateTime utcNow)
    {
        var resolution = resolvedAt is { } recorded
            ? DateTime.SpecifyKind(recorded, DateTimeKind.Utc)
            : (DateTime?)null;
        if (targetHours is not (> 0) || createdAt == default ||
            createdAt > DateTime.MaxValue.AddHours(-targetHours.Value))
            return new(Unknown, targetHours, null, resolution, null, null, null, null, utcNow);

        var deadline = DateTime.SpecifyKind(createdAt.AddHours(targetHours.Value), DateTimeKind.Utc);
        var riskStarts = deadline.AddHours(-targetHours.Value / 4d);
        var completed = Ticket.IsResolvedStatus(status);
        var end = completed ? resolvedAt : utcNow;
        if (end is null || end < createdAt)
            return new(Unknown, targetHours, deadline, resolution, null, null, null, null, utcNow);

        var elapsed = (end.Value - createdAt).TotalHours;
        var remaining = (deadline - end.Value).TotalHours;
        var slaStatus = completed
            ? remaining < 0 ? Missed : Met
            : end > deadline ? Breached : end >= riskStarts ? AtRisk : Within;

        return new(slaStatus, targetHours, deadline, resolution, elapsed, Math.Max(remaining, 0),
            Math.Max(-remaining, 0), completed ? null : riskStarts, utcNow);
    }

    public static double? ComplianceRate(int met, int missed) =>
        met + missed == 0 ? null : (double)Math.Round(100m * met / (met + missed), 1);

    public static double? ComplianceRate(IEnumerable<Ticket> tickets, DateTime utcNow)
    {
        var outcomes = tickets.Select(t => Evaluate(t.CreatedAt, t.ResolvedAt, t.Status, t.SlaTargetHours, utcNow).Status)
            .ToLookup(status => status);
        return ComplianceRate(outcomes[Met].Count(), outcomes[Missed].Count());
    }
}
