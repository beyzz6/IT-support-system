using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class NotificationsController(NotificationService notifications) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery, Range(1, 1_000_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        [FromQuery] bool? isRead = null,
        CancellationToken cancellationToken = default)
    {
        var query = Inbox().AsNoTracking();
        if (isRead is bool value) query = query.Where(n => n.IsRead == value);

        var items = await query.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize).Take(pageSize + 1)
            .Select(n => new
            {
                n.Id, n.TicketId, n.Type, n.Title, n.Message, n.IsRead,
                CreatedAt = DateTime.SpecifyKind(n.CreatedAt, DateTimeKind.Utc),
                ReadAt = n.ReadAt == null ? (DateTime?)null : DateTime.SpecifyKind(n.ReadAt.Value, DateTimeKind.Utc)
            })
            .ToListAsync(cancellationToken);

        return Ok(new { Items = items.Take(pageSize), Page = page, PageSize = pageSize, HasMore = items.Count > pageSize });
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount(CancellationToken cancellationToken) =>
        Ok(new { Count = await Inbox().CountAsync(n => !n.IsRead, cancellationToken) });

    [HttpPut("{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken cancellationToken)
    {
        var match = Inbox().Where(n => n.Id == id);
        var updated = await MarkRead(match, cancellationToken);
        return updated > 0 || await match.AnyAsync(cancellationToken) ? NoContent() : NotFound();
    }

    [HttpPut("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken cancellationToken)
    {
        await MarkRead(Inbox(), cancellationToken);
        return NoContent();
    }

    private IQueryable<Notification> Inbox() =>
        notifications.Inbox(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), User.FindFirstValue(ClaimTypes.Role));

    private static Task<int> MarkRead(IQueryable<Notification> query, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        return query.Where(n => !n.IsRead).ExecuteUpdateAsync(
            setters => setters.SetProperty(n => n.IsRead, true).SetProperty(n => n.ReadAt, now), cancellationToken);
    }
}
