using System.Data;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

public sealed class SlaNotificationWorker(IServiceScopeFactory scopes, ILogger<SlaNotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ScanAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("SLA notification scan failed and will retry ({ErrorType}).", ex.GetType().Name);
            }
        }
    }

    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        var lastId = 0;
        while (true)
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var batch = await db.Tickets.AsNoTracking()
                .Where(t => t.Id > lastId && t.SlaTargetHours > 0 && t.ResolvedAt == null)
                .OrderBy(t => t.Id)
                .Select(t => new { t.Id, t.CreatedAt, t.Status, t.SlaTargetHours })
                .Take(100)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0) return;
            lastId = batch[^1].Id;

            foreach (var ticket in batch)
            {
                var status = SlaService.Evaluate(ticket.CreatedAt, null, ticket.Status, ticket.SlaTargetHours, DateTime.UtcNow).Status;
                if (status is SlaService.AtRisk or SlaService.Breached)
                    await CheckTicketAsync(ticket.Id, cancellationToken);
            }
        }
    }

    private async Task CheckTicketAsync(int ticketId, CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken))
        {
            var ticket = await db.Tickets.FindAsync([ticketId], cancellationToken);
            if (ticket is null || Ticket.IsResolvedStatus(ticket.Status)) return;

            var result = SlaService.Evaluate(ticket.CreatedAt, ticket.ResolvedAt, ticket.Status, ticket.SlaTargetHours, DateTime.UtcNow);
            await notifications.SlaAlertAsync(ticket, result.Status, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        await notifications.PublishAsync();
    }
}
