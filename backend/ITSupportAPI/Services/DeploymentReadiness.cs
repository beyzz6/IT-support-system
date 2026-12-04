using System.Net;
using System.Net.Sockets;
using ITSupportAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ITSupportAPI.Services;

internal sealed class DeploymentReadiness(ApplicationDbContext db, AttachmentStorage storage,
    IConfiguration config, IHostEnvironment environment) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
    {
        try
        {
            if (!await db.Database.CanConnectAsync(cancellationToken) ||
                (await db.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                return HealthCheckResult.Unhealthy();
            storage.VerifyWritable();
            var scanner = config["Attachments:ClamAvPort"];
            if (environment.IsProduction() || environment.IsEnvironment("DockerDemo") || scanner is not null)
            {
                if (!int.TryParse(scanner, out var port) || port is < 1 or > 65535)
                    return HealthCheckResult.Unhealthy();
                using var client = new TcpClient();
                await client.ConnectAsync(IPAddress.Loopback, port, cancellationToken);
                await using var stream = client.GetStream();
                await stream.WriteAsync("zPING\0"u8.ToArray(), cancellationToken);
                var response = new byte[5];
                await stream.ReadExactlyAsync(response, cancellationToken);
                if (!response.AsSpan().SequenceEqual("PONG\0"u8)) return HealthCheckResult.Unhealthy();
            }
            return HealthCheckResult.Healthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
