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
public class AnalyticsController(ApplicationDbContext context) : ControllerBase
{
    [HttpGet("technicians")]
    public async Task<IActionResult> GetTechnicians(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken)
    {
        if (from > to)
            return BadRequest("The start date must be on or before the end date.");

        var tickets = context.Tickets.AsNoTracking().ForDepartment(departmentId);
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
            WorkloadShare = IncidentMetrics.Percentage(technician.Metrics.OpenIncidents, team.OpenIncidents)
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
                WorkloadShare = IncidentMetrics.Percentage(team.OpenIncidents, team.OpenIncidents)
            },
            Technicians = technicians
        });
    }
}
