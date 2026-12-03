using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class SlaController(ApplicationDbContext context) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary([FromQuery] SlaFilters filters, CancellationToken cancellationToken)
    {
        if (filters.From > filters.To) return InvalidDates();

        var incidents = await ReadIncidents(filters, cancellationToken);
        var counts = CountOutcomes(incidents);
        var priorities = incidents.GroupBy(row => row.Priority).OrderBy(group => group.Key).Select(group =>
        {
            var outcomes = CountOutcomes(group);
            return new { Priority = group.Key, outcomes.SlaMet, outcomes.SlaMissed, outcomes.ComplianceRate };
        });

        return Ok(new { counts.TotalEvaluated, counts.ComplianceRate, counts.WithinSla, counts.AtRisk,
            counts.Breached, counts.SlaMet, counts.SlaMissed, counts.Unknown, PriorityCompliance = priorities });
    }

    [HttpGet("incidents")]
    public async Task<IActionResult> Incidents([FromQuery] SlaFilters filters, CancellationToken cancellationToken)
    {
        if (filters.From > filters.To) return InvalidDates();
        return Ok(await ReadIncidents(filters, cancellationToken));
    }

    private IActionResult InvalidDates() => BadRequest("The start date must be on or before the end date.");

    private async Task<List<SlaIncident>> ReadIncidents(SlaFilters filters, CancellationToken cancellationToken)
    {
        var query = context.Tickets.AsNoTracking().ForDepartment(filters.DepartmentId);
        if (filters.From is { } from)
        {
            var start = from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.CreatedAt >= start);
        }
        if (filters.To is { } to && to < DateOnly.MaxValue)
        {
            var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(t => t.CreatedAt < end);
        }
        if (filters.TechnicianId is { } technicianId)
            query = query.Where(t => t.AssignedToId == technicianId);
        if (filters.Search?.Trim() is { Length: > 0 } search)
        {
            var idSearch = search.StartsWith("INC-", StringComparison.OrdinalIgnoreCase) ? search[4..] : search;
            int.TryParse(idSearch, out var id);
            query = query.Where(t => t.Id == id || t.Title.Contains(search));
        }

        var rows = await query.OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new { t.Id, t.Title, t.Priority, t.Status, t.CreatedAt, t.ResolvedAt, t.SlaTargetHours,
                t.AssignedToId, AssignedTo = t.AssignedTo != null ? t.AssignedTo.FullName : null })
            .ToListAsync(cancellationToken);

        var utcNow = DateTime.UtcNow;
        var priority = string.IsNullOrWhiteSpace(filters.Priority) ? null : Ticket.NormalizePriority(filters.Priority);
        return rows.Select(t => new SlaIncident(t.Id, t.Title, Ticket.NormalizePriority(t.Priority),
                Ticket.NormalizeStatus(t.Status), t.AssignedToId, t.AssignedTo,
                DateTime.SpecifyKind(t.CreatedAt, DateTimeKind.Utc),
                SlaService.Evaluate(t.CreatedAt, t.ResolvedAt, t.Status, t.SlaTargetHours, utcNow)))
            .Where(t => priority is null || string.Equals(t.Priority, priority, StringComparison.OrdinalIgnoreCase))
            .Where(t => string.IsNullOrWhiteSpace(filters.Status) ||
                string.Equals(t.Sla.Status, filters.Status.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static OutcomeCounts CountOutcomes(IEnumerable<SlaIncident> incidents)
    {
        var counts = incidents.ToLookup(t => t.Sla.Status);
        return new(counts[SlaService.Within].Count(), counts[SlaService.AtRisk].Count(),
            counts[SlaService.Breached].Count(), counts[SlaService.Met].Count(),
            counts[SlaService.Missed].Count(), counts[SlaService.Unknown].Count());
    }

    public sealed record SlaFilters(DateOnly? From, DateOnly? To, string? Priority,
        int? TechnicianId, string? Status, string? Search, int? DepartmentId);

    private sealed record SlaIncident(int Id, string Title, string Priority, string Status,
        int? AssignedToId, string? AssignedTo, DateTime CreatedAtUtc, SlaEvaluation Sla);

    private sealed record OutcomeCounts(int WithinSla, int AtRisk, int Breached, int SlaMet, int SlaMissed, int Unknown)
    {
        public int TotalEvaluated => WithinSla + AtRisk + Breached + SlaMet + SlaMissed;
        public double? ComplianceRate => SlaService.ComplianceRate(SlaMet, SlaMissed);
    }
}
