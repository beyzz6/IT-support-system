using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ITSupportAPI.Services;

namespace ITSupportAPI.Hubs;

[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string Changed = "NotificationsChanged";
    public const string SessionInvalidated = "SessionInvalidated";
}

public sealed class NotificationUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var id = connection.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var version = connection.User?.FindFirstValue(JwtSettings.SessionClaim);
        return int.TryParse(id, out var userId) && Guid.TryParseExact(version, "N", out var session)
            ? Address(userId, session)
            : null;
    }

    public static string Address(int userId, Guid version) =>
        $"{userId.ToString(CultureInfo.InvariantCulture)}:{version:N}";
}
