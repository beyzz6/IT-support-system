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
        var total = _context.Tickets.Count();
        var newCount = _context.Tickets.Count(t => t.Status == "Bekliyor" || t.Status == "New");
        var inProgress = _context.Tickets.Count(t => t.Status == "Devam Ediyor" || t.Status == "In Progress");
        var resolved = _context.Tickets.Count(t => t.Status == "Tamamlandı" || t.Status == "Resolved");
        var closed = _context.Tickets.Count(t => t.Status == "Closed");
        var critical = _context.Tickets.Count(t => t.Priority.Contains("Critical") || t.Priority.Contains("Yüksek") || t.Priority == "High");

        double slaRate = total > 0 ? Math.Round(((double)(resolved + closed) / total) * 100, 1) : 100.0;

        return new DashboardDto
        {
            TotalIncidents = total,
            NewIncidents = newCount,
            InProgressIncidents = inProgress,
            ResolvedIncidents = resolved,
            ClosedIncidents = closed,
            CriticalIncidents = critical,
            SlaComplianceRate = slaRate
        };
    }
}