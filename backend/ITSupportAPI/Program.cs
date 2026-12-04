using ITSupportAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.OpenApi.Models;
using System.Text.Json.Serialization;
using System.Security.Claims;
using ITSupportAPI.Hubs;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
var builder = WebApplication.CreateBuilder(args);
string[] frontendOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ??
    (builder.Environment.IsProduction() ? [] : ["http://localhost:5173"]);
var testConnection = Environment.GetEnvironmentVariable(TestIsolation.ConnectionVariable);
var testing = builder.Environment.IsEnvironment(TestIsolation.EnvironmentName);
if (!testing && (testConnection is not null || Environment.GetEnvironmentVariable("IT_SUPPORT_TEST_JWT") is not null ||
    Environment.GetEnvironmentVariable("IT_SUPPORT_TEST_RUN") is not null))
    throw new InvalidOperationException("The isolated SQL connection is only accepted in the Testing environment.");
var isolation = testing ? TestIsolation.Parse(testConnection) : null;
var jwt = JwtSettings.Load(builder.Environment, builder.Configuration);
var proxy = DeploymentConfiguration.Proxy(builder.Configuration, builder.Environment);
var connection = DeploymentConfiguration.Connection(builder.Configuration, builder.Environment, isolation?.ConnectionString);
var operation = builder.Configuration["operation"];
if (builder.Environment.IsProduction() && (frontendOrigins.Length == 0 ||
    frontendOrigins.Any(origin => !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps || uri.GetLeftPart(UriPartial.Authority) != origin)))
    throw new InvalidOperationException("Production requires explicit HTTPS frontend origins.");
if ((builder.Environment.IsProduction() || builder.Environment.IsEnvironment("DockerDemo")) &&
    (string.IsNullOrWhiteSpace(builder.Configuration["Attachments:StoragePath"]) ||
     !int.TryParse(builder.Configuration["Attachments:ClamAvPort"], out var scannerPort) ||
     scannerPort is < 1 or > 65535))
    throw new InvalidOperationException("Deployment requires explicit attachment storage and a local scanner port.");
if (isolation is not null)
{
    await isolation.VerifyCatalogAsync();
    isolation.PrepareStorage(builder.Environment.ContentRootPath, builder.Configuration["Attachments:StoragePath"]);
    builder.Configuration["Attachments:StoragePath"] = isolation.StoragePath;
}

builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Http.Connections", LogLevel.Warning);
builder.Services.AddSignalR();
builder.Services.AddHealthChecks().AddCheck<DeploymentReadiness>("deployment", tags: ["ready"], timeout: TimeSpan.FromSeconds(5));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<IUserIdProvider, NotificationUserIdProvider>();
builder.Services.AddSingleton<NotificationDelivery>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddSingleton<AttachmentStorage>();
builder.Services.AddSingleton<AttachmentScanner>();
builder.Services.AddScoped<AttachmentService>();
if (!testing)
{
    builder.Services.AddHostedService<SlaNotificationWorker>();
    builder.Services.AddHostedService<AttachmentCleanupWorker>();
}
builder.Services.AddScoped<ReportService>();
builder.Services.AddSingleton<ExcelReportService>();
builder.Services.AddSingleton<PdfReportService>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth-login", context => AuthLimit(context, 12));
    options.AddPolicy("auth-register", context => AuthLimit(context, 5));
    options.AddConcurrencyLimiter("reports", limiter =>
    {
        limiter.PermitLimit = 2;
        limiter.QueueLimit = 0;
    });
    options.AddConcurrencyLimiter("attachment-upload", limiter =>
    {
        limiter.PermitLimit = 4;
        limiter.QueueLimit = 0;
    });
    options.AddConcurrencyLimiter("attachment-download", limiter =>
    {
        limiter.PermitLimit = 8;
        limiter.QueueLimit = 0;
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp", policy =>
    {
        policy
            .WithOrigins(frontendOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// SQL Server
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        connection));

// Controller'lar
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.ReferenceHandler =
            ReferenceHandler.IgnoreCycles;
    });

// JWT
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,

            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = jwt.SigningKey,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

            ClockSkew = TimeSpan.Zero
        };

        options.IncludeErrorDetails = false;

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (context.HttpContext.WebSockets.IsWebSocketRequest &&
                    context.HttpContext.Items.TryGetValue(JwtSettings.WebSocketToken, out var token))
                {
                    context.Token = token as string;
                }
                return Task.CompletedTask;
            },
            OnTokenValidated = async context =>
            {
                var userIdClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var tokenRole = context.Principal?.FindFirst(ClaimTypes.Role)?.Value;

                if (!int.TryParse(userIdClaim, out var userId) || string.IsNullOrEmpty(tokenRole) ||
                    !Guid.TryParseExact(context.Principal?.FindFirstValue(JwtSettings.SessionClaim), "N", out var version))
                {
                    context.Fail("Invalid session claims.");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<ApplicationDbContext>();
                var current = await db.Users
                    .Where(user => user.Id == userId)
                    .Select(user => new { user.Role, user.SessionVersion })
                    .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

                if (current is null || current.Role != tokenRole || current.SessionVersion != version)
                {
                    context.Fail("The user or role has changed.");
                }
            }
        };
    });

// Swagger
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT token giriniz."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();
if (operation is not null)
{
    try { await DeploymentOperations.RunAsync(app, operation, connection); }
    catch (Exception)
    {
        Console.Error.WriteLine("Deployment operation failed. Verify the configured database, operation and provisioning secrets.");
        Environment.ExitCode = 1;
    }
    return;
}

if (proxy is not null)
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
        ForwardLimit = 1,
        RequireHeaderSymmetry = true,
    };
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
    forwarded.KnownProxies.Add(proxy);
    app.UseForwardedHeaders(forwarded);
}

if (app.Environment.IsProduction()) app.UseHsts();

app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments(NotificationHub.Path) &&
        context.Request.Query.TryGetValue("access_token", out var token))
    {
        if (context.Request.Path == NotificationHub.Path && token.Count == 1)
            context.Items[JwtSettings.WebSocketToken] = token[0];
        context.Request.QueryString = QueryString.Create(QueryHelpers.ParseQuery(context.Request.QueryString.Value)
            .Where(item => !item.Key.Equals("access_token", StringComparison.OrdinalIgnoreCase)));
    }
    context.Response.Headers.XContentTypeOptions = "nosniff";
    context.Response.Headers.XFrameOptions = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (context.Request.Path.StartsWithSegments("/api")) context.Response.Headers.CacheControl = "no-store";
    await next(context);
});

// Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!testing && !app.Environment.IsEnvironment("DockerDemo"))
    app.UseWhen(context => !context.Request.Path.StartsWithSegments("/health"), branch => branch.UseHttpsRedirection());
if (app.Environment.IsProduction())
{
    app.Use(async (context, next) =>
    {
        if (!context.Request.IsHttps && !context.Request.Path.StartsWithSegments("/health"))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        await next(context);
    });
}

// CORS
app.UseCors("AllowReactApp");
var webSockets = new WebSocketOptions();
foreach (var origin in frontendOrigins) webSockets.AllowedOrigins.Add(origin);
app.UseWebSockets(webSockets);

app.UseExceptionHandler(errorApp => errorApp.Run(context =>
    Results.Problem(statusCode: StatusCodes.Status500InternalServerError).ExecuteAsync(context)));

// JWT
app.UseAuthentication();

app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapHub<NotificationHub>(NotificationHub.Path, options => options.CloseOnAuthenticationExpiration = true);

app.Run();

static RateLimitPartition<string> AuthLimit(HttpContext context, int limit) =>
    RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });

public partial class Program;
