using ITSupportAPI.Data;
using ITSupportAPI.DTOs;
using ITSupportAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using ITSupportAPI.Services;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CommentController : ControllerBase
{
    private readonly ApplicationDbContext _context;
    private readonly NotificationService _notifications;

    public CommentController(ApplicationDbContext context, NotificationService notifications)
    {
        _context = context;
        _notifications = notifications;
    }

    // Comments are visible only to an admin, the reporter, or the assigned technician.
    private bool CanAccessTicket(Ticket ticket, int userId)
    {
        return User.IsInRole("Admin") ||
            (User.IsInRole("Employee") && ticket.UserId == userId) ||
            (User.IsInRole("Technician") && ticket.AssignedToId == userId);
    }

    [Authorize]
    [HttpPost("{ticketId}")]
    public async Task<IActionResult> AddComment(int ticketId, CreateCommentDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Content))
        {
            return BadRequest("Comment content cannot be empty.");
        }

        var userId = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        var ticket = _context.Tickets.Find(ticketId);

        if (ticket == null)
        {
            return NotFound("Incident not found.");
        }
        if (!CanAccessTicket(ticket, userId)) return Forbid();

        var comment = new Comment
        {
            Content = request.Content,
            CreatedAt = DateTime.UtcNow,
            UserId = userId,
            TicketId = ticketId
        };

        _context.Comments.Add(comment);

        // Also add a history entry
        var user = _context.Users.Find(userId);
        _context.TicketHistories.Add(new TicketHistory
        {
            Action = $"Comment posted by {user?.FullName ?? "User"}.",
            CreatedAt = DateTime.UtcNow,
            TicketId = ticketId,
            UserId = userId
        });

        await _notifications.CommentAddedAsync(ticket, userId);
        await _context.SaveChangesAsync();
        await _notifications.PublishAsync();

        return Ok(new
        {
            comment.Id,
            comment.Content,
            comment.CreatedAt,
            UserName = user?.FullName ?? "Unknown",
            UserRole = user?.Role ?? "User"
        });
    }

    [Authorize]
    [HttpGet("{ticketId}")]
    public IActionResult GetComments(int ticketId)
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized();

        var ticket = _context.Tickets.Find(ticketId);
        if (ticket == null) return NotFound("Incident not found.");
        if (!CanAccessTicket(ticket, userId)) return Forbid();

        var comments = _context.Comments
            .Include(c => c.User)
            .Where(c => c.TicketId == ticketId)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new
            {
                c.Id,
                c.Content,
                c.CreatedAt,
                UserName = c.User != null ? c.User.FullName : "Unknown",
                UserRole = c.User != null ? c.User.Role : "User"
            })
            .ToList();

        return Ok(comments);
    }
}