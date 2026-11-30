using ITSupportAPI.Models;
using ITSupportAPI.Data;
using ITSupportAPI.DTOs;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

public class TicketService : ITicketService
{
    private readonly ApplicationDbContext _context;

    public TicketService(ApplicationDbContext context)
    {
        _context = context;
    }

    public List<TicketResponseDto> GetTickets(string role, int userId)
    {
        var query = _context.Tickets
            .Include(t => t.User)
            .Include(t => t.AssignedTo)
            .AsQueryable();

        if (role != "Admin" && role != "Technician")
        {
            query = query.Where(t => t.UserId == userId);
        }

        return query
            .Select(t => new TicketResponseDto
            {
                Id = t.Id,
                Title = t.Title,
                Description = t.Description,
                Status = t.Status,
                Category = t.Category,
                Priority = t.Priority,
                CreatedAt = t.CreatedAt,
                UserId = t.UserId,
                CreatedBy = t.User != null ? t.User.FullName : "Unknown",
                CreatedByEmail = t.User != null ? t.User.Email : null,
                AssignedToId = t.AssignedToId,
                AssignedTo = t.AssignedTo != null ? t.AssignedTo.FullName : null
            })
            .ToList();
    }

    public DashboardDto GetDashboard()
    {
        var tickets = _context.Tickets.AsNoTracking().ToList();
        var statuses = tickets.ToLookup(ticket => Ticket.NormalizeStatus(ticket.Status));

        return new DashboardDto
        {
            TotalIncidents = tickets.Count,
            NewIncidents = statuses["New"].Count(),
            PendingIncidents = statuses["Pending"].Count(),
            InProgressIncidents = statuses["In Progress"].Count(),
            ResolvedIncidents = statuses["Resolved"].Count(),
            ClosedIncidents = statuses["Closed"].Count(),
            CriticalIncidents = tickets.Count(ticket => Ticket.NormalizePriority(ticket.Priority) == "P1 - Critical"),
            SlaComplianceRate = SlaService.ComplianceRate(tickets, DateTime.UtcNow)
        };
    }
}