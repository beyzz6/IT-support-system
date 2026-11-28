using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AnalyticsController(ApplicationDbContext context) : ControllerBase
{
    [HttpGet("technicians")]
    public async Task<IActionResult> GetTechnicians(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        if (from > to)
            return BadRequest("The start date must be on or before the end date.");

        var tickets = context.Tickets.AsNoTracking();
        if (from is { } firstDay)
        {
            var start = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            tickets = tickets.Where(ticket => ticket.CreatedAt >= start);
        }

        if (to is { } lastDay && lastDay < DateOnly.MaxValue)
        {
            var end = lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            tickets = tickets.Where(ticket => ticket.CreatedAt < end);
        }

        var rows = await (
            from technician in context.Users.AsNoTracking()
            where technician.Role == "Technician"
            join ticket in tickets on technician.Id equals ticket.AssignedToId into assignments
            from ticket in assignments.DefaultIfEmpty()
            orderby technician.FullName, technician.Id
            select new
            {
                TechnicianId = technician.Id,
                technician.FullName,
                TicketId = (int?)ticket.Id,
                ticket.Status,
                ticket.Priority,
                CreatedAt = (DateTime?)ticket.CreatedAt,
                ticket.ResolvedAt
            }).ToListAsync(cancellationToken);

        var team = new IncidentMetrics();
        var assignmentsByTechnician = rows.GroupBy(row => new { row.TechnicianId, row.FullName }).Select(group =>
        {
            var metrics = new IncidentMetrics();
            foreach (var ticket in group.Where(row => row.TicketId.HasValue))
            {
                metrics.Add(ticket.Status, ticket.Priority, ticket.CreatedAt!.Value, ticket.ResolvedAt);
            }

            team.Merge(metrics);
            return new { group.Key.TechnicianId, group.Key.FullName, Metrics = metrics };
        }).ToList();

        var technicians = assignmentsByTechnician.Select(technician => new
        {
            technician.TechnicianId,
            technician.FullName,
            technician.Metrics.TotalAssigned,
            technician.Metrics.OpenIncidents,
            technician.Metrics.ResolvedIncidents,
            technician.Metrics.ResolutionRate,
            technician.Metrics.AverageResolutionHours,
            technician.Metrics.OpenCriticalIncidents,
            WorkloadShare = Percentage(technician.Metrics.OpenIncidents, team.OpenIncidents)
        }).ToList();

        return Ok(new
        {
            DateField = nameof(Ticket.CreatedAt),
            TimeZone = "UTC",
            Attribution = "CurrentAssignee",
            From = from,
            To = to,
            Summary = new
            {
                TechnicianCount = technicians.Count,
                team.TotalAssigned,
                team.OpenIncidents,
                team.ResolvedIncidents,
                team.ResolutionRate,
                team.AverageResolutionHours,
                team.OpenCriticalIncidents,
                WorkloadShare = Percentage(team.OpenIncidents, team.OpenIncidents)
            },
            Technicians = technicians
        });
    }

    private static double Percentage(int count, int total) =>
        total == 0 ? 0 : Math.Round(100.0 * count / total, 1);

    private sealed class IncidentMetrics
    {
        private int _timedIncidents;
        private double _totalResolutionHours;

        public int TotalAssigned { get; private set; }
        public int ResolvedIncidents { get; private set; }
        public int OpenIncidents => TotalAssigned - ResolvedIncidents;
        public int OpenCriticalIncidents { get; private set; }
        public double ResolutionRate => Percentage(ResolvedIncidents, TotalAssigned);
        public double? AverageResolutionHours => _timedIncidents == 0 ? null : Math.Round(_totalResolutionHours / _timedIncidents, 2);

        public void Add(string status, string priority, DateTime createdAt, DateTime? resolvedAt)
        {
            TotalAssigned++;

            if (Ticket.IsResolvedStatus(status))
            {
                ResolvedIncidents++;
                if (resolvedAt is { } end && end >= createdAt)
                {
                    _timedIncidents++;
                    _totalResolutionHours += (end - createdAt).TotalHours;
                }
            }
            else if (Ticket.NormalizePriority(priority) == "P1 - Critical")
            {
                OpenCriticalIncidents++;
            }
        }

        public void Merge(IncidentMetrics metrics)
        {
            TotalAssigned += metrics.TotalAssigned;
            ResolvedIncidents += metrics.ResolvedIncidents;
            OpenCriticalIncidents += metrics.OpenCriticalIncidents;
            _timedIncidents += metrics._timedIncidents;
            _totalResolutionHours += metrics._totalResolutionHours;
        }
    }
}
