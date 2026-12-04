using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.Services;

internal static class DeploymentOperations
{
    public static async Task RunAsync(WebApplication app, string operation, string? connectionString)
    {
        if ((!app.Environment.IsProduction() && !app.Environment.IsEnvironment("DockerDemo")) ||
            operation is not ("migrate" or "provision-admin"))
            throw new InvalidOperationException("Invalid deployment operation or environment.");

        var sql = new SqlConnectionStringBuilder(connectionString);
        var catalog = sql.InitialCatalog;
        sql.InitialCatalog = "master";
        await using var connection = new SqlConnection(sql.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource,
                @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 20000;
            SELECT @result;
            """;
        command.Parameters.AddWithValue("@resource", "ITSupport/deployment/" + catalog.ToUpperInvariant());
        if (await command.ExecuteScalarAsync() is not int result || result < 0)
            throw new InvalidOperationException("Unable to obtain the deployment lock.");

        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        if (operation == "migrate")
        {
            await db.Database.MigrateAsync();
            return;
        }

        if ((await db.Database.GetPendingMigrationsAsync()).Any())
            throw new InvalidOperationException("Apply migrations before provisioning.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.Users.AnyAsync(user => user.Role == "Admin"))
            throw new InvalidOperationException("An administrator is already present.");

        var email = app.Configuration["Deployment:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = DeploymentConfiguration.ReadSecret(app.Configuration["Deployment:AdminPasswordFile"]);
        if (string.IsNullOrEmpty(email) || email.Length > 254 || !new EmailAddressAttribute().IsValid(email) ||
            password is null || password.Length < 16 || password.Any(char.IsControl) || Encoding.UTF8.GetByteCount(password) > 72)
            throw new InvalidOperationException("Valid provisioning settings and a strong password file are required.");
        if (await db.Users.AnyAsync(user => user.Email.ToLower() == email))
            throw new InvalidOperationException("Provisioning requires a new email address.");

        db.Users.Add(new User { Email = email, FullName = "Administrator", Role = "Admin",
            Password = BCrypt.Net.BCrypt.HashPassword(password) });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
