using ITSupportAPI.Data;
using ITSupportAPI.Hubs;
using ITSupportAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

public sealed class NotificationService(ApplicationDbContext db, NotificationDelivery delivery)
{
    private readonly HashSet<string> addresses = [];

    public IQueryable<Notification> Inbox(int userId, string? role) =>
        db.Notifications.Where(n => n.UserId == userId &&
            (n.TicketId == null || role == "Admin" ||
                (role == "Employee" && n.Ticket!.UserId == userId) ||
                (role == "Technician" && n.Ticket!.AssignedToId == userId)));

    public Task TicketCreatedAsync(Ticket ticket, int actor) =>
        QueueAsync(ticket, actor, "TicketCreated", "New incident", "A new incident was reported.", includeAdmins: true);

    public async Task AssignmentChangedAsync(Ticket ticket, int? previousAssignee, int actor)
    {
        if (ticket.AssignedToId == previousAssignee) return;

        if (previousAssignee is int previousId)
        {
            var version = await db.Users.Where(u => u.Id == previousId).Select(u => (Guid?)u.SessionVersion).SingleOrDefaultAsync();
            if (version is { } current) addresses.Add(NotificationUserIdProvider.Address(previousId, current));
        }

        await (previousAssignee is null
            ? QueueAsync(ticket, actor, "TicketAssigned", "Incident assigned", "A technician was assigned to an incident.")
            : QueueAsync(ticket, actor, "TicketReassigned", "Incident reassigned", "An incident was assigned to a different technician."));
    }

    public Task CommentAddedAsync(Ticket ticket, int actor) =>
        QueueAsync(ticket, actor, "CommentAdded", "New comment", "A comment was added to an incident.");

    public Task AttachmentUploadedAsync(Ticket ticket, int actor, CancellationToken cancellationToken) =>
        QueueAsync(ticket, actor, "AttachmentUploaded", "New attachment", "A file was added to an incident.",
            cancellationToken: cancellationToken);

    public Task StatusChangedAsync(Ticket ticket, string previousStatus, int actor)
    {
        var status = Ticket.NormalizeStatus(ticket.Status);
        if (status == Ticket.NormalizeStatus(previousStatus)) return Task.CompletedTask;

        if (Ticket.IsResolvedStatus(previousStatus) && !Ticket.IsResolvedStatus(status))
            return QueueAsync(ticket, actor, "TicketReopened", "Incident reopened", "An incident was reopened.");
        if (status == "Resolved")
            return QueueAsync(ticket, actor, "TicketResolved", "Incident resolved", "An incident was resolved.");

        return QueueAsync(ticket, actor, "StatusChanged", "Incident status changed", "An incident's status was updated.");
    }

    public Task SlaAlertAsync(Ticket ticket, string status, CancellationToken cancellationToken) =>
        status switch
        {
            SlaService.AtRisk => QueueAsync(ticket, null, "SlaAtRisk", "SLA at risk",
                "An incident is approaching its SLA deadline.", true, $"sla:{ticket.Id}:risk", cancellationToken),
            SlaService.Breached => QueueAsync(ticket, null, "SlaBreached", "SLA breached",
                "An incident has passed its SLA deadline.", true, $"sla:{ticket.Id}:breached", cancellationToken),
            _ => Task.CompletedTask
        };

    public Task PublishAsync() => delivery.PublishAsync(addresses);

    private async Task QueueAsync(Ticket ticket, int? actor, string type, string title, string message,
        bool includeAdmins = false, string? key = null, CancellationToken cancellationToken = default)
    {
        var recipients = await db.Users
            .Where(u => u.Id != actor &&
                ((u.Role == "Employee" && u.Id == ticket.UserId) ||
                 (u.Role == "Technician" && u.Id == ticket.AssignedToId) ||
                 (u.Role == "Admin" && (includeAdmins || u.Id == ticket.UserId || u.Id == ticket.AssignedToId))))
            .Select(u => new { u.Id, u.SessionVersion })
            .ToListAsync(cancellationToken);

        var notified = key is null
            ? []
            : await db.Notifications.Where(n => n.DeduplicationKey == key).Select(n => n.UserId).ToListAsync(cancellationToken);
        var now = DateTime.UtcNow;
        foreach (var recipient in recipients)
        {
            if (notified.Contains(recipient.Id)) continue;

            db.Notifications.Add(new Notification
            {
                UserId = recipient.Id,
                Ticket = ticket,
                Type = type,
                Title = title,
                Message = message,
                CreatedAt = now,
                DeduplicationKey = key
            });
            addresses.Add(NotificationUserIdProvider.Address(recipient.Id, recipient.SessionVersion));
        }
    }
}
