using ITSupportAPI.Data;
using ITSupportAPI.DTOs;
using ITSupportAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CommentController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public CommentController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Authorize]
    [HttpPost("{ticketId}")]
    public IActionResult AddComment(int ticketId, CreateCommentDto request)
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

        _context.SaveChanges();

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