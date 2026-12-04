using ITSupportAPI.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ITSupportAPI.IntegrationTests;

public class MigrationTests
{
    [Fact]
    public async Task Upgrade_preserves_department_ticket_and_sla_data_and_keeps_the_snapshot_in_sync()
    {
        var source = TestIsolation.Parse(Environment.GetEnvironmentVariable(TestIsolation.ConnectionVariable));
        var candidate = new SqlConnectionStringBuilder(source.ConnectionString)
        {
            InitialCatalog = $"ITSupport_Test_{Guid.NewGuid():N}"
        };
        var isolation = TestIsolation.Parse(candidate.ConnectionString);
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlServer(isolation.ConnectionString).Options;
        await using var db = new ApplicationDbContext(options);
        var migrations = db.GetService<IMigrator>();
        await migrations.MigrateAsync("20261203185645_AddDepartments");
        await isolation.VerifyCatalogAsync();
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Departments (Name, IsActive, CreatedAt) VALUES (N'Migration QA', 1, '2026-01-01');
            DECLARE @department int = SCOPE_IDENTITY();
            INSERT INTO Users (Email, FullName, Password, Role, DepartmentId)
            VALUES (N'migration@example.invalid', N'Migration QA', N'non-login fixture', N'Employee', @department);
            DECLARE @user int = SCOPE_IDENTITY();
            INSERT INTO Tickets (Title, Description, Status, Category, Priority, CreatedAt, ResolvedAt, SlaTargetHours, UserId, DepartmentId)
            VALUES (N'Previous schema incident', N'Synthetic', N'Resolved', N'Network', N'P1 - Critical',
                '2026-01-01T00:00:00', '2026-01-01T02:00:00', 4, @user, @department);
            """);

        await db.Database.MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        var user = await db.Users.SingleAsync();
        var ticket = await db.Tickets.Include(t => t.Department).SingleAsync();
        Assert.Equal(Guid.Empty, user.SessionVersion);
        Assert.Equal(user.Id, ticket.UserId);
        Assert.Equal(user.DepartmentId, ticket.DepartmentId);
        Assert.Equal("Migration QA", ticket.Department!.Name);
        Assert.Equal(4, ticket.SlaTargetHours);
        Assert.Equal(new DateTime(2026, 1, 1, 2, 0, 0), ticket.ResolvedAt);

        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO Departments (Name, IsActive, CreatedAt) VALUES (N'Migration QA', 1, '2026-01-01');"));
        await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(
            "UPDATE Tickets SET DepartmentId = -1;"));
    }
}
