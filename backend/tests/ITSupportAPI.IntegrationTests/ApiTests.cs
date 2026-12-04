using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace ITSupportAPI.IntegrationTests;

public class ApiTests(SqlFixture fixture) : IClassFixture<SqlFixture>
{
    private static readonly HttpMethod Get = HttpMethod.Get;
    private static readonly HttpMethod Post = HttpMethod.Post;
    private static readonly HttpMethod Put = HttpMethod.Put;
    private static readonly HttpMethod Delete = HttpMethod.Delete;

    [Fact]
    public async Task Health_endpoints_return_only_public_status()
    {
        foreach (var path in new[] { "/health/live", "/health/ready" })
        {
            var result = await Send(Get, path, HttpStatusCode.OK);
            Assert.Equal("Healthy", System.Text.Encoding.UTF8.GetString(result));
        }
    }

    [Fact]
    public async Task Test_host_requires_the_explicit_catalog_and_disables_workers()
    {
        Assert.DoesNotContain(fixture.App.Services.GetServices<IHostedService>(), worker =>
            worker is SlaNotificationWorker or AttachmentCleanupWorker);
        await fixture.Isolation.VerifyCatalogAsync();
        var connection = Environment.GetEnvironmentVariable("IT_SUPPORT_TEST_SQL");
        try
        {
            Environment.SetEnvironmentVariable("IT_SUPPORT_TEST_SQL", null);
            await using var app = new TestApplication();
            var error = Assert.Throws<InvalidOperationException>(() => app.CreateClient());
            Assert.Contains("explicit isolated SQL Server", error.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("IT_SUPPORT_TEST_SQL", connection);
        }
    }

    [Fact]
    public async Task Authentication_headers_and_role_boundaries()
    {
        await Send(Get, "/api/User", HttpStatusCode.Unauthorized);
        var employee = await fixture.Token("employee");
        var technician = await fixture.Token("tech");
        foreach (var path in new[] { "/api/User", "/api/Department", "/api/Analytics/technicians", "/api/Sla/summary", "/api/Reports/options" })
        {
            await Send(Get, path, HttpStatusCode.Forbidden, employee);
            await Send(Get, path, HttpStatusCode.Forbidden, technician);
            await Send(Get, path, HttpStatusCode.OK, await fixture.Token("admin"));
        }
        using var response = await fixture.Client.GetAsync("/api/User");
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.True(response.Headers.CacheControl!.NoStore);
        var expired = await fixture.Token("employee", DateTime.UtcNow.AddMinutes(-1));
        await Send(Post, "/hubs/notifications/negotiate?negotiateVersion=1", HttpStatusCode.Unauthorized, expired);
    }

    [Fact]
    public async Task Auth_rate_limits_apply_before_processing_invalid_requests()
    {
        await using var app = new TestApplication();
        using var client = app.CreateClient();
        foreach (var (path, limit) in new[] { ("login", 12), ("register", 5) })
        {
            for (var count = 0; count <= limit; count++)
            {
                using var response = await client.PostAsJsonAsync("/api/Auth/" + path, new { email = "" });
                Assert.Equal(count < limit ? HttpStatusCode.BadRequest : HttpStatusCode.TooManyRequests, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task Ticket_crud_assignment_comments_and_audit_are_role_scoped()
    {
        var admin = await fixture.Token("admin");
        var tech = await fixture.Token("tech");
        var owner = await fixture.Token("employee");
        var other = await fixture.Token("other");
        var ticket = await CreateTicket(owner);
        await Send(Get, $"/api/Incident/{ticket}", HttpStatusCode.Forbidden, other);
        await Send(Get, $"/api/Incident/{ticket}", HttpStatusCode.Forbidden, tech);
        await Send(Put, $"/api/Incident/{ticket}/assign", HttpStatusCode.Forbidden, owner, new { technicianId = fixture.Ids["tech"] });
        await Send(Put, $"/api/Incident/{ticket}/assign", HttpStatusCode.OK, admin, new { technicianId = fixture.Ids["tech"] });
        await Send(Put, $"/api/Incident/{ticket}", HttpStatusCode.OK, tech,
            new { title = "Updated integration fixture", description = "Test description", status = "In Progress", priority = "P1 - Critical" });
        await Send(Post, $"/api/Comment/{ticket}", HttpStatusCode.OK, tech, new { content = "Isolated technician reply" });
        await Send(Get, $"/api/Comment/{ticket}", HttpStatusCode.OK, owner);
        await Send(Get, $"/api/Comment/{ticket}", HttpStatusCode.Forbidden, other);
        await Send(Put, $"/api/Incident/{ticket}/status", HttpStatusCode.OK, tech, new { status = "Resolved" });
        var history = (await Json(Get, $"/api/Incident/{ticket}", HttpStatusCode.OK, owner)).GetProperty("histories");
        Assert.True(history.GetArrayLength() >= 4);
        await Send(Delete, $"/api/Incident/{ticket}", HttpStatusCode.Forbidden, tech);
        await Send(Delete, $"/api/Incident/{ticket}", HttpStatusCode.OK, admin);
        await Send(Get, $"/api/Incident/{ticket}", HttpStatusCode.NotFound, owner);
    }

    [Fact]
    public async Task Role_round_trip_and_password_changes_do_not_revive_revoked_tokens()
    {
        var admin = await fixture.Token("admin");
        var previous = await fixture.Token("other");
        await Send(Put, $"/api/User/{fixture.Ids["other"]}/role", HttpStatusCode.OK, admin, new { role = "Technician" });
        await Send(Get, "/api/Incident/me", HttpStatusCode.Unauthorized, previous);
        await Send(Put, $"/api/User/{fixture.Ids["other"]}/role", HttpStatusCode.OK, admin, new { role = "Employee" });
        await Send(Post, "/hubs/notifications/negotiate?negotiateVersion=1", HttpStatusCode.Unauthorized, previous);

        var email = $"fixture-{Guid.NewGuid():N}@example.invalid";
        await Send(Post, "/api/Auth/register", HttpStatusCode.OK, body: new { email, fullName = "Disposable", password = SqlFixture.Password });
        var fresh = await Login(email, SqlFixture.Password);
        await Send(Post, "/api/Auth/password", HttpStatusCode.NoContent, fresh,
            new { currentPassword = SqlFixture.Password, newPassword = "isolated-new-password" });
        await Send(Get, "/api/Incident/me", HttpStatusCode.Unauthorized, fresh);
        var newToken = await Login(email, "isolated-new-password");
        await Send(Get, "/api/Incident/me", HttpStatusCode.OK, newToken);
        await Send(Post, "/api/Auth/revoke-sessions", HttpStatusCode.NoContent, newToken);
        await Send(Get, "/api/Incident/me", HttpStatusCode.Unauthorized, newToken);
    }

    [Fact]
    public async Task SignalR_invalidates_the_previous_version_and_rest_remains_authoritative()
    {
        var token = await fixture.Token("other");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(fixture.Client.BaseAddress!, "/hubs/notifications"), options =>
            {
                options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => fixture.App.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            }).Build();
        var revokedOrDisconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On("NotificationsChanged", () => subscribed.TrySetResult());
        connection.On(NotificationHubEvent, () => revokedOrDisconnected.TrySetResult());
        connection.Closed += _ =>
        {
            revokedOrDisconnected.TrySetResult();
            return Task.CompletedTask;
        };
        await connection.StartAsync(timeout.Token);
        await using var db = fixture.OpenDb();
        var user = await db.Users.AsNoTracking().SingleAsync(user => user.Id == fixture.Ids["other"]);
        var destination = ITSupportAPI.Hubs.NotificationUserIdProvider.Address(user.Id, user.SessionVersion);
        var delivery = fixture.App.Services.GetRequiredService<NotificationDelivery>();
        while (!subscribed.Task.IsCompleted)
        {
            timeout.Token.ThrowIfCancellationRequested();
            await delivery.PublishAsync([destination]);
            await Task.WhenAny(subscribed.Task, Task.Delay(75, timeout.Token));
        }
        await Send(Post, "/api/Auth/revoke-sessions", HttpStatusCode.NoContent, token);
        await Send(Get, "/api/Notifications", HttpStatusCode.Unauthorized, token);
        // Long polling may be denied on its next request before it receives the best-effort invalidation message.
        await revokedOrDisconnected.Task.WaitAsync(timeout.Token);
    }

    [Fact]
    public async Task SignalR_connection_closes_when_its_token_expires()
    {
        var token = await fixture.Token("tech", DateTime.UtcNow.AddSeconds(5));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(fixture.Client.BaseAddress!, "/hubs/notifications"), options =>
            {
                options.Transports = Microsoft.AspNetCore.Http.Connections.HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => fixture.App.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            }).Build();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        await connection.StartAsync(timeout.Token);
        await closed.Task.WaitAsync(timeout.Token);
        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }

    [Fact]
    public async Task Department_assignments_are_historical_and_include_real_sla_totals()
    {
        var admin = await fixture.Token("admin");
        var owner = await fixture.Token("employee");
        var name = $"Ops {Guid.NewGuid():N}";
        var department = (await Json(Post, "/api/Department", HttpStatusCode.OK, admin, new { name })).GetProperty("id").GetInt32();
        await Send(Post, "/api/Department", HttpStatusCode.Conflict, admin, new { name = name.ToUpperInvariant() });
        await Send(Put, $"/api/Department/users/{fixture.Ids["employee"]}", HttpStatusCode.OK, admin, new { departmentId = department });
        var ticket = await CreateTicket(owner);
        await Send(Put, $"/api/Department/{department}/active", HttpStatusCode.OK, admin, new { isActive = false });
        await Send(Put, $"/api/Department/users/{fixture.Ids["other"]}", HttpStatusCode.Conflict, admin, new { departmentId = department });
        await Send(Put, $"/api/Department/users/{fixture.Ids["employee"]}", HttpStatusCode.OK, admin, new { departmentId = (int?)null });
        var details = await Json(Get, $"/api/Incident/{ticket}", HttpStatusCode.OK, owner);
        Assert.Equal(department, details.GetProperty("departmentId").GetInt32());
        var summary = await Json(Get, $"/api/Sla/summary?departmentId={department}", HttpStatusCode.OK, admin);
        Assert.Equal(1, summary.GetProperty("totalEvaluated").GetInt32());
        var report = await Json(Get, $"/api/Reports/preview?type=incidents&departmentId={department}", HttpStatusCode.OK, admin);
        Assert.Equal(1, report.GetProperty("recordCount").GetInt32());
        var excel = await Send(Get, $"/api/Reports/export/excel?type=incidents&departmentId={department}", HttpStatusCode.OK, admin);
        var pdf = await Send(Get, $"/api/Reports/export/pdf?type=incidents&departmentId={department}", HttpStatusCode.OK, admin);
        Assert.True(excel.AsSpan().StartsWith("PK"u8));
        Assert.True(pdf.AsSpan().StartsWith("%PDF-"u8));
    }

    [Fact]
    public async Task Notifications_are_private_and_sla_duplicates_are_suppressed()
    {
        var ticket = await CreateTicket(await fixture.Token("employee"));
        var admin = await fixture.Token("admin");
        using var scope = fixture.App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ITSupportAPI.Data.ApplicationDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
        var item = await db.Tickets.FindAsync(ticket) ?? throw new InvalidOperationException();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            await service.SlaAlertAsync(item, SlaService.Breached, default);
            await db.SaveChangesAsync();
        }
        Assert.Equal(1, await db.Notifications.CountAsync(n => n.TicketId == ticket && n.UserId == fixture.Ids["admin"] && n.Type == "SlaBreached"));
        var notification = await db.Notifications.SingleAsync(n => n.TicketId == ticket && n.UserId == fixture.Ids["admin"] && n.Type == "SlaBreached");
        await Send(Put, $"/api/Notifications/{notification.Id}/read", HttpStatusCode.NotFound, await fixture.Token("other"));
        await Send(Put, $"/api/Notifications/{notification.Id}/read", HttpStatusCode.NoContent, admin);
    }

    [Fact]
    public async Task Attachment_download_serves_only_the_verified_snapshot()
    {
        var owner = await fixture.Token("employee");
        var ticket = await CreateTicket(owner);
        var contents = "safe fixture bytes"u8.ToArray();
        using var upload = new MultipartFormDataContent();
        using var payload = new ByteArrayContent(contents);
        payload.Headers.ContentType = new MediaTypeHeaderValue("text/plain");
        upload.Add(payload, "file", "fixture.txt");
        var attachment = (await Json(Post, $"/api/Incident/{ticket}/attachments", HttpStatusCode.Created, owner, upload)).GetProperty("id").GetInt32();
        var download = $"/api/Incident/{ticket}/attachments/{attachment}/download";
        Assert.Equal(contents, await Send(Get, download, HttpStatusCode.OK, owner));
        await Send(Get, download, HttpStatusCode.Forbidden, await fixture.Token("other"));
        await using var db = fixture.OpenDb();
        var stored = await db.TicketAttachments.SingleAsync(a => a.Id == attachment);
        var path = Path.Combine(fixture.Isolation.StoragePath, ".attachment-storage", stored.StoredFileName);
        await File.WriteAllBytesAsync(path, new byte[contents.Length]);
        await Send(Get, download, HttpStatusCode.NotFound, owner);
        await File.WriteAllBytesAsync(path, contents);
    }

    [Fact]
    public async Task Cleanup_worker_waits_for_its_period_and_then_removes_only_an_orphan()
    {
        var clock = new CleanupClock(DateTimeOffset.UtcNow);
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton(fixture.App.Services.GetRequiredService<AttachmentStorage>());
        services.AddScoped(_ => fixture.OpenDb());
        services.AddScoped<AttachmentService>();
        await using var provider = services.BuildServiceProvider();
        using var worker = new AttachmentCleanupWorker(provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AttachmentCleanupWorker>.Instance, clock);
        var path = Path.Combine(fixture.Isolation.StoragePath, ".attachment-storage");
        Directory.CreateDirectory(path);
        var orphan = Path.Combine(path, Guid.NewGuid().ToString("N"));
        await File.WriteAllTextAsync(orphan, "isolated orphan");
        File.SetLastWriteTimeUtc(orphan, clock.GetUtcNow().UtcDateTime.AddHours(-2));
        await worker.StartAsync(default);
        await clock.TimerCreated.Task.WaitAsync(TimeSpan.FromSeconds(10));
        clock.Advance(TimeSpan.FromMinutes(29));
        Assert.True(File.Exists(orphan));
        clock.Advance(TimeSpan.FromMinutes(1));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (File.Exists(orphan)) await Task.Delay(30, timeout.Token);
        await worker.StopAsync(default);
    }

    private sealed class CleanupClock(DateTimeOffset start) : FakeTimeProvider(start)
    {
        public TaskCompletionSource TimerCreated { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            TimerCreated.TrySetResult();
            return timer;
        }
    }

    private const string NotificationHubEvent = "SessionInvalidated";

    private async Task<string> Login(string email, string password) =>
        (await Json(Post, "/api/Auth/login", HttpStatusCode.OK, body: new { email, password })).GetProperty("token").GetString()!;

    private async Task<int> CreateTicket(string token) =>
        (await Json(Post, "/api/Incident", HttpStatusCode.OK, token,
            new { title = $"Integration {Guid.NewGuid():N}", description = "Isolated SQL test", priority = "P1 - Critical" })).GetProperty("id").GetInt32();

    private async Task<JsonElement> Json(HttpMethod method, string path, HttpStatusCode expected, string? token = null, object? body = null)
    {
        using var json = JsonDocument.Parse(await Send(method, path, expected, token, body));
        return json.RootElement.Clone();
    }

    private async Task<byte[]> Send(HttpMethod method, string path, HttpStatusCode expected, string? token = null, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = body as HttpContent ?? JsonContent.Create(body);
        using var response = await fixture.Client.SendAsync(request);
        Assert.True(response.StatusCode == expected, $"{method} {path.Split('?')[0]} returned {(int)response.StatusCode}, expected {(int)expected}.");
        return await response.Content.ReadAsByteArrayAsync();
    }
}
