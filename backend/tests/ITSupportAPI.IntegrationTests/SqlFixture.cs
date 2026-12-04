using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ITSupportAPI.IntegrationTests;

internal sealed class TestApplication : WebApplicationFactory<Program>
{
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.UseEnvironment(TestIsolation.EnvironmentName);
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "ITSupportAPI", "ITSupportAPI.csproj")))
            root = root.Parent;
        builder.UseContentRoot(Path.Combine(root?.FullName ?? throw new InvalidOperationException("Backend root unavailable."), "ITSupportAPI"));
    }
}

public sealed class SqlFixture : IAsyncLifetime
{
    internal TestIsolation Isolation { get; } = TestIsolation.Parse(Environment.GetEnvironmentVariable(TestIsolation.ConnectionVariable));
    internal TestApplication App { get; } = new();
    internal HttpClient Client { get; private set; } = null!;
    internal Dictionary<string, int> Ids { get; } = new();
    public const string Password = "isolated-test-password";

    public async Task InitializeAsync()
    {
        // Use exactly the validated named catalog. EF creates and migrates that catalog if absent.
        await using var db = OpenDb();
        await db.Database.MigrateAsync();
        await Isolation.VerifyCatalogAsync();
        var hash = BCrypt.Net.BCrypt.HashPassword(Password, 4);
        foreach (var (name, role) in new[] { ("admin", "Admin"), ("tech", "Technician"), ("employee", "Employee"), ("other", "Employee") })
        {
            var email = name + "@example.invalid";
            var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email);
            if (user is null)
            {
                user = new User { Email = email, Role = role, FullName = $"Isolated {name}", Password = hash };
                db.Users.Add(user);
                await db.SaveChangesAsync();
            }
            if (user.Role != role) throw new InvalidOperationException("Use a fresh test catalog for the requested test run.");
            Ids.Add(name, user.Id);
        }
        Client = App.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
    }

    internal ApplicationDbContext OpenDb() => new(
        new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(Isolation.ConnectionString).Options);

    internal async Task<string> Token(string user, DateTime? expires = null)
    {
        await using var db = OpenDb();
        var model = await db.Users.AsNoTracking().SingleAsync(u => u.Id == Ids[user]);
        var jwt = App.Services.GetRequiredService<JwtSettings>();
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, model.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Role, model.Role),
            new Claim(JwtSettings.SessionClaim, model.SessionVersion.ToString("N"))
        };
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(jwt.Issuer, jwt.Audience, claims,
            expires: expires ?? DateTime.UtcNow.AddMinutes(5), signingCredentials: new SigningCredentials(jwt.SigningKey, SecurityAlgorithms.HmacSha256)));
    }

    public async Task DisposeAsync()
    {
        Client?.Dispose();
        await App.DisposeAsync();
        // The isolated database is kept for E2E or manual inspection.
    }
}
