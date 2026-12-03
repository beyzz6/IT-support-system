using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ITSupportAPI.Models;
using ITSupportAPI.Data;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using ITSupportAPI.DTOs;
using ITSupportAPI.Services;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Route("api/Incident")]
public class TicketController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly NotificationService _notifications;

    public TicketController(ApplicationDbContext context, NotificationService notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    // ADMIN TEST
    [Authorize(Roles = "Admin")]
    [HttpGet("admin-panel")]
    public IActionResult AdminPanel()
    {
        return Ok("Welcome to the Admin Panel.");
    }

    // GET LOGGED-IN USER INFO
    [Authorize]
    [HttpGet("me")]
    public IActionResult GetCurrentUser()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var email = User.FindFirst(ClaimTypes.Email)?.Value;
        var name = User.FindFirst(ClaimTypes.Name)?.Value;
        var role = User.FindFirst(ClaimTypes.Role)?.Value;

        return Ok(new
        {
            UserId = userId,
            Email = email,
            FullName = name,
            Role = role
        });
    }

    // GET ALL TECHNICIANS (FOR ASSIGNMENT DROPDOWNS)
    [Authorize(Roles = "Admin")]
    [HttpGet("technicians")]
    public IActionResult GetTechnicians()
    {
        var technicians = _context.Users
            .Where(u => u.Role == "Technician" || u.Role == "Admin")
            .Select(u => new TechnicianDto
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email
            })
            .ToList();

        return Ok(technicians);
    }

    // GET INCIDENTS (Supports filtering and search)
    [Authorize]
    [HttpGet]
    public IActionResult GetTickets([FromQuery] string? search, [FromQuery] string? status, [FromQuery] string? priority, [FromQuery] string? category, [FromQuery] int? departmentId)
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value;
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null)
        {
            return Unauthorized();
        }

        int userId = int.Parse(userIdClaim.Value);

        var query = _context.Tickets
            .Include(t => t.User)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
            .Include(t => t.Histories)
                .ThenInclude(h => h.User)
            .AsQueryable();

        // Restrict incident listings by the caller's role.
        if (role == "Employee")
        {
            query = query.Where(t => t.UserId == userId);
        }
        else if (role == "Technician")
        {
            query = query.Where(t => t.AssignedToId == userId);
        }
        else if (role != "Admin")
        {
            return Forbid();
        }

        query = query.ForDepartment(departmentId);

        // Filters
        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(t => t.Status.ToLower() == status.ToLower());
        }

        if (!string.IsNullOrWhiteSpace(priority))
        {
            query = query.Where(t => t.Priority.ToLower() == priority.ToLower());
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(t => t.Category.ToLower() == category.ToLower());
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.ToLower();
            query = query.Where(t => t.Title.ToLower().Contains(s) || 
                                     t.Description.ToLower().Contains(s) || 
                                     t.Id.ToString().Contains(s));
        }

        var utcNow = DateTime.UtcNow;
        var incidents = query
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new TicketResponseDto
            {
                Id = t.Id,
                Title = t.Title,
                Description = t.Description,
                Status = Ticket.NormalizeStatus(t.Status),
                Category = string.IsNullOrEmpty(t.Category) ? "General IT" : t.Category,
                Priority = Ticket.NormalizePriority(t.Priority),
                CreatedAt = t.CreatedAt,
                Sla = SlaService.Evaluate(t.CreatedAt, t.ResolvedAt, t.Status, t.SlaTargetHours, utcNow),
                DepartmentId = t.DepartmentId,
                DepartmentName = t.Department != null ? t.Department.Name : null,
                UserId = t.UserId,
                CreatedBy = t.User != null ? t.User.FullName : "Unknown",
                CreatedByEmail = t.User != null ? t.User.Email : null,
                AssignedToId = t.AssignedToId,
                AssignedTo = t.AssignedTo != null ? t.AssignedTo.FullName : null,
                CommentsCount = t.Comments.Count,
                Histories = t.Histories.OrderByDescending(h => h.CreatedAt).Select(h => new HistoryDto
                {
                    Id = h.Id,
                    Action = h.Action,
                    CreatedAt = h.CreatedAt,
                    UserFullName = h.User != null ? h.User.FullName : "System"
                }).ToList()
            })
            .ToList();

        return Ok(incidents);
    }

    // GET SINGLE INCIDENT DETAILS
    [Authorize]
    [HttpGet("{id}")]
    public IActionResult GetTicketById(int id)
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value;
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

        if (userIdClaim == null) return Unauthorized();
        int userId = int.Parse(userIdClaim.Value);

        var t = _context.Tickets
            .Include(t => t.Department)
            .Include(t => t.User)
            .Include(t => t.AssignedTo)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .Include(t => t.Histories)
                .ThenInclude(h => h.User)
            .FirstOrDefault(t => t.Id == id);

        if (t == null) return NotFound("Incident not found.");

        if (!CanAccessTicket(t, userId))
        {
            return Forbid();
        }

        var result = new TicketResponseDto
        {
            Id = t.Id,
            Title = t.Title,
            Description = t.Description,
            Status = Ticket.NormalizeStatus(t.Status),
            Category = string.IsNullOrEmpty(t.Category) ? "General IT" : t.Category,
            Priority = Ticket.NormalizePriority(t.Priority),
            CreatedAt = t.CreatedAt,
            Sla = SlaService.Evaluate(t.CreatedAt, t.ResolvedAt, t.Status, t.SlaTargetHours, DateTime.UtcNow),
            DepartmentId = t.DepartmentId,
            DepartmentName = t.Department?.Name,
            UserId = t.UserId,
            CreatedBy = t.User != null ? t.User.FullName : "Unknown",
            CreatedByEmail = t.User != null ? t.User.Email : null,
            AssignedToId = t.AssignedToId,
            AssignedTo = t.AssignedTo != null ? t.AssignedTo.FullName : null,
            CommentsCount = t.Comments.Count,
            Histories = t.Histories.OrderByDescending(h => h.CreatedAt).Select(h => new HistoryDto
            {
                Id = h.Id,
                Action = h.Action,
                CreatedAt = h.CreatedAt,
                UserFullName = h.User != null ? h.User.FullName : "System"
            }).ToList()
        };

        return Ok(result);
    }

    // CREATE INCIDENT
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> CreateTicket(CreateTicketDto request)
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
        if (userIdClaim == null) return Unauthorized();
        int userId = int.Parse(userIdClaim.Value);

        var targetHours = SlaService.TargetHours(request.Priority);
        if (targetHours is null) return BadRequest("Invalid incident priority.");
        var reporter = await _context.Users.AsNoTracking().Where(user => user.Id == userId)
            .Select(user => new { user.DepartmentId }).SingleOrDefaultAsync();
        if (reporter is null) return Unauthorized();

        var incident = new Ticket
        {
            Title = request.Title,
            Description = request.Description,
            Category = string.IsNullOrWhiteSpace(request.Category) ? "Software & Applications" : request.Category,
            Priority = string.IsNullOrWhiteSpace(request.Priority) ? "P3 - Medium" : request.Priority,
            Status = "New",
            CreatedAt = DateTime.UtcNow,
            SlaTargetHours = targetHours,
            DepartmentId = reporter.DepartmentId,
            UserId = userId
        };

        _context.Tickets.Add(incident);

        var history = new TicketHistory
        {
            Action = "Incident reported.",
            CreatedAt = DateTime.UtcNow,
            Ticket = incident,
            UserId = userId
        };

        _context.TicketHistories.Add(history);
        await _notifications.TicketCreatedAsync(incident, userId);
        await _context.SaveChangesAsync();
        await _notifications.PublishAsync();

        return Ok(incident);
    }

    // UPDATE INCIDENT
    [Authorize(Roles = "Admin,Technician")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTicket(int id, Ticket updatedTicket)
    {
        var ticket = _context.Tickets.Find(id);
        if (ticket == null) return NotFound("Incident not found.");

        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        if (!CanAccessTicket(ticket, userId)) return Forbid();

        var previousStatus = ticket.Status;
        ticket.ChangeStatus(updatedTicket.Status, DateTime.UtcNow);
        ticket.Title = updatedTicket.Title;
        ticket.Description = updatedTicket.Description;
        if (!string.IsNullOrEmpty(updatedTicket.Priority)) ticket.Priority = updatedTicket.Priority;
        if (!string.IsNullOrEmpty(updatedTicket.Category)) ticket.Category = updatedTicket.Category;

        _context.TicketHistories.Add(new TicketHistory
        {
            Action = $"Incident details updated. Status: {ticket.Status}",
            CreatedAt = DateTime.UtcNow,
            TicketId = ticket.Id,
            UserId = userId
        });

        await _notifications.StatusChangedAsync(ticket, previousStatus, userId);
        if (!await TrySaveTicketChangesAsync()) return Conflict("The incident changed. Refresh and try again.");
        await _notifications.PublishAsync();
        return Ok(ticket);
    }

    // UPDATE INCIDENT STATUS
    [Authorize(Roles = "Admin,Technician")]
    [HttpPut("{id}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateStatusDto request)
    {
        var ticket = _context.Tickets.Find(id);
        if (ticket == null) return NotFound("Incident not found.");

        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        if (!CanAccessTicket(ticket, userId)) return Forbid();

        var validStatuses = new[] { "New", "In Progress", "Pending", "Resolved", "Closed" };
        if (request.Status == null || !validStatuses.Contains(request.Status))
            return BadRequest("Invalid incident status.");

        var oldStatus = Ticket.NormalizeStatus(ticket.Status);
        ticket.ChangeStatus(request.Status, DateTime.UtcNow);

        var note = string.IsNullOrWhiteSpace(request.Comment)
            ? $"Status changed from {oldStatus} to {request.Status}."
            : $"Status changed to {request.Status}. Note: {request.Comment}";

        _context.TicketHistories.Add(new TicketHistory
        {
            Action = note,
            CreatedAt = DateTime.UtcNow,
            TicketId = ticket.Id,
            UserId = userId
        });

        await _notifications.StatusChangedAsync(ticket, oldStatus, userId);
        if (!await TrySaveTicketChangesAsync()) return Conflict("The incident changed. Refresh and try again.");
        await _notifications.PublishAsync();

        return Ok(new { Message = "Incident status updated successfully.", Status = ticket.Status });
    }

    // ADMIN ASSIGN TECHNICIAN
    [Authorize(Roles = "Admin")]
    [HttpPut("{id}/assign")]
    public async Task<IActionResult> AssignTicket(int id, AssignTicketDto request)
    {
        var ticket = _context.Tickets.Find(id);
        if (ticket == null) return NotFound("Incident not found.");

        var technician = _context.Users.FirstOrDefault(u => u.Id == request.TechnicianId && (u.Role == "Technician" || u.Role == "Admin"));
        if (technician == null)
        {
            return BadRequest("Selected technician was not found.");
        }

        var adminUserId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

        var previousAssignee = ticket.AssignedToId;
        ticket.AssignedToId = technician.Id;
        if (ticket.Status == "Bekliyor" || ticket.Status == "New" || string.IsNullOrEmpty(ticket.Status))
        {
            ticket.ChangeStatus("In Progress", DateTime.UtcNow);
        }

        _context.TicketHistories.Add(new TicketHistory
        {
            Action = $"Incident assigned to technician {technician.FullName}.",
            CreatedAt = DateTime.UtcNow,
            TicketId = ticket.Id,
            UserId = adminUserId
        });

        await _notifications.AssignmentChangedAsync(ticket, previousAssignee, adminUserId);
        if (!await TrySaveTicketChangesAsync()) return Conflict("The incident changed. Refresh and try again.");
        await _notifications.PublishAsync();

        return Ok(new
        {
            Message = "Incident successfully assigned.",
            Technician = technician.FullName
        });
    }

    // TECHNICIAN COMPLETE / RESOLVE INCIDENT
    [Authorize(Roles = "Technician,Admin")]
    [HttpPut("{id}/complete")]
    public async Task<IActionResult> CompleteTicket(int id)
    {
        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var role = User.FindFirst(ClaimTypes.Role)?.Value;

        var ticket = _context.Tickets.FirstOrDefault(t => t.Id == id);
        if (ticket == null) return NotFound("Incident not found.");

        if (role == "Technician" && ticket.AssignedToId != userId)
        {
            return BadRequest("This incident is not assigned to you.");
        }

        var previousStatus = ticket.Status;
        ticket.ChangeStatus("Resolved", DateTime.UtcNow);

        _context.TicketHistories.Add(new TicketHistory
        {
            Action = "Incident marked as Resolved.",
            CreatedAt = DateTime.UtcNow,
            TicketId = ticket.Id,
            UserId = userId
        });

        await _notifications.StatusChangedAsync(ticket, previousStatus, userId);
        if (!await TrySaveTicketChangesAsync()) return Conflict("The incident changed. Refresh and try again.");
        await _notifications.PublishAsync();

        return Ok(new
        {
            Message = "Incident marked as resolved.",
            Status = ticket.Status
        });
    }

    // TECHNICIAN MY ASSIGNED INCIDENTS
    [Authorize(Roles = "Technician,Admin")]
    [HttpGet("my-assigned-tickets")]
    public IActionResult GetMyAssignedTickets()
    {
        var technicianId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var utcNow = DateTime.UtcNow;

        var tickets = _context.Tickets
            .Include(t => t.User)
            .Where(t => t.AssignedToId == technicianId)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new TicketResponseDto
            {
                Id = t.Id,
                Title = t.Title,
                Description = t.Description,
                Status = Ticket.NormalizeStatus(t.Status),
                Category = string.IsNullOrEmpty(t.Category) ? "General IT" : t.Category,
                Priority = Ticket.NormalizePriority(t.Priority),
                CreatedAt = t.CreatedAt,
                Sla = SlaService.Evaluate(t.CreatedAt, t.ResolvedAt, t.Status, t.SlaTargetHours, utcNow),
                DepartmentId = t.DepartmentId,
                DepartmentName = t.Department != null ? t.Department.Name : null,
                UserId = t.UserId,
                CreatedBy = t.User != null ? t.User.FullName : "Unknown",
                CreatedByEmail = t.User != null ? t.User.Email : null,
                AssignedToId = t.AssignedToId,
                AssignedTo = t.AssignedTo != null ? t.AssignedTo.FullName : null
            })
            .ToList();

        return Ok(tickets);
    }

    // DELETE INCIDENT
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTicket(int id, [FromServices] AttachmentService attachments,
        [FromServices] AttachmentStorage storage, CancellationToken cancellationToken)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var ticket = await attachments.LockTicketAsync(id, cancellationToken);
        if (ticket == null) return NotFound("Incident not found.");

        var files = await attachments.ForTicket(id).Select(a => a.StoredFileName).ToListAsync(cancellationToken);
        _context.Tickets.Remove(ticket);
        if (!await TrySaveTicketChangesAsync()) return Conflict("The incident changed. Refresh and try again.");
        await transaction.CommitAsync(CancellationToken.None);
        foreach (var file in files) storage.Delete(file);

        return Ok(new { Message = "Incident deleted successfully." });
    }

    // DASHBOARD METRICS
    [Authorize]
    [HttpGet("dashboard")]
    public IActionResult GetDashboard([FromQuery] int? departmentId)
    {
        var role = User.FindFirst(ClaimTypes.Role)?.Value;
        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);

        IQueryable<Ticket> query = _context.Tickets;
        if (role == "Employee")
        {
            query = query.Where(t => t.UserId == userId);
        }
        else if (role == "Technician")
        {
            query = query.Where(t => t.AssignedToId == userId);
        }
        else if (role != "Admin")
        {
            return Forbid();
        }

        var allIncidents = query.ForDepartment(departmentId).ToList();

        int total = allIncidents.Count;
        int newCount = allIncidents.Count(t => Ticket.NormalizeStatus(t.Status) == "New");
        int pendingCount = allIncidents.Count(t => Ticket.NormalizeStatus(t.Status) == "Pending");
        int inProgressCount = allIncidents.Count(t => Ticket.NormalizeStatus(t.Status) == "In Progress");
        int resolvedCount = allIncidents.Count(t => Ticket.NormalizeStatus(t.Status) == "Resolved");
        int closedCount = allIncidents.Count(t => Ticket.NormalizeStatus(t.Status) == "Closed");
        int criticalCount = allIncidents.Count(t => Ticket.NormalizePriority(t.Priority) == "P1 - Critical");

        return Ok(new DashboardDto
        {
            TotalIncidents = total,
            NewIncidents = newCount,
            PendingIncidents = pendingCount,
            InProgressIncidents = inProgressCount,
            ResolvedIncidents = resolvedCount,
            ClosedIncidents = closedCount,
            CriticalIncidents = criticalCount,
            SlaComplianceRate = SlaService.ComplianceRate(allIncidents, DateTime.UtcNow)
        });
    }

    // Admin: all incidents; Employee: reported incidents; Technician: assigned incidents.
    private bool CanAccessTicket(Ticket ticket, int userId)
    {
        return User.IsInRole("Admin") ||
            (User.IsInRole("Employee") && ticket.UserId == userId) ||
            (User.IsInRole("Technician") && ticket.AssignedToId == userId);
    }

    private async Task<bool> TrySaveTicketChangesAsync()
    {
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

}
