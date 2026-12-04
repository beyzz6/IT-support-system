using ITSupportAPI.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace ITSupportAPI.Services;

public sealed class NotificationDelivery(IHubContext<NotificationHub> hub, ILogger<NotificationDelivery> logger)
{
    public async Task PublishAsync(IEnumerable<string> addresses)
    {
        var recipients = addresses.Distinct().ToList();
        if (recipients.Count == 0) return;

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await hub.Clients.Users(recipients).SendAsync(NotificationHub.Changed, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Notification refresh delivery failed ({ErrorType}).", ex.GetType().Name);
        }
    }

    public async Task RevokeAsync(string address)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await hub.Clients.User(address).SendAsync(NotificationHub.SessionInvalidated, timeout.Token);
        }
        catch (Exception ex)
        {
            logger.LogWarning("Session invalidation delivery failed ({ErrorType}).", ex.GetType().Name);
        }
    }
}
