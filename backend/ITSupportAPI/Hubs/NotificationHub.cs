using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ITSupportAPI.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string Changed = "NotificationsChanged";
}

public sealed class NotificationUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var id = connection.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = connection.User?.FindFirstValue(ClaimTypes.Role);
        return int.TryParse(id, out var userId) && role is not null ? Address(userId, role) : null;
    }

    public static string Address(int userId, string role) =>
        $"{userId.ToString(CultureInfo.InvariantCulture)}:{role}";
}
