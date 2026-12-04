using System.Security.Cryptography;
using ITSupportAPI.Data;
using ITSupportAPI.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ITSupportAPI.IntegrationTests;

public sealed class BackupTests(SqlFixture fixture) : IClassFixture<SqlFixture>
{
    [Fact]
    public async Task Sql_backup_restores_to_another_catalog_with_matching_attachment_bytes()
    {
        var source = fixture.Isolation;
        var id = Guid.NewGuid().ToString("N");
        var destination = TestIsolation.Parse(new SqlConnectionStringBuilder(source.ConnectionString)
        {
            InitialCatalog = "ITSupport_Test_" + id
        }.ConnectionString);
        Assert.NotEqual(destination.Catalog, source.Catalog);
        await source.VerifyCatalogAsync();
        await using var sourceDb = fixture.OpenDb();
        var fixtureFile = "isolated restore drill"u8.ToArray();
        var fixtureName = Guid.NewGuid().ToString("N");
        var ticket = new Ticket
        {
            UserId = fixture.Ids["employee"], Title = "Isolated restore drill", Status = "New",
            CreatedAt = DateTime.UtcNow, Priority = "P3 - Medium", SlaTargetHours = 24
        };
        sourceDb.Tickets.Add(ticket);
        await sourceDb.SaveChangesAsync();
        var sourceStorage = Path.Combine(source.StoragePath, ".attachment-storage");
        Directory.CreateDirectory(sourceStorage);
        await File.WriteAllBytesAsync(Path.Combine(sourceStorage, fixtureName), fixtureFile);
        sourceDb.TicketAttachments.Add(new TicketAttachment
        {
            TicketId = ticket.Id, UploadedById = fixture.Ids["employee"],
            StoredFileName = fixtureName, OriginalFileName = "restore-fixture.txt", ContentType = "text/plain",
            CreatedAt = DateTime.UtcNow, FileSize = fixtureFile.LongLength, SHA256Hash = Convert.ToHexString(SHA256.HashData(fixtureFile))
        });
        await sourceDb.SaveChangesAsync();

        var metadata = await sourceDb.TicketAttachments.AsNoTracking().ToListAsync();
        var snapshotStorage = Path.Combine(destination.StoragePath, ".attachment-storage");
        Directory.CreateDirectory(snapshotStorage);
        foreach (var file in metadata)
            File.Copy(Path.Combine(sourceStorage, file.StoredFileName), Path.Combine(snapshotStorage, file.StoredFileName));

        await using var connection = new SqlConnection(source.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandTimeout = 300;
        command.CommandText = "SELECT CONVERT(nvarchar(4000), SERVERPROPERTY('InstanceDefaultBackupPath'))";
        var folder = (string)(await command.ExecuteScalarAsync() ?? throw new InvalidOperationException("SQL backup directory is missing."));
        var backup = Path.Combine(folder, "it-support-isolated-" + id + ".bak");
        command.Parameters.AddWithValue("@path", backup);
        command.CommandText = $"BACKUP DATABASE [{source.Catalog}] TO DISK=@path WITH COPY_ONLY, CHECKSUM";
        await command.ExecuteNonQueryAsync();
        command.CommandText = "RESTORE VERIFYONLY FROM DISK=@path WITH CHECKSUM";
        await command.ExecuteNonQueryAsync();

        command.CommandText = "RESTORE FILELISTONLY FROM DISK=@path";
        var moves = new List<string>();
        await using (var files = await command.ExecuteReaderAsync())
        {
            while (await files.ReadAsync())
            {
                var logical = files.GetString(files.GetOrdinal("LogicalName"));
                var original = files.GetString(files.GetOrdinal("PhysicalName"));
                var path = Path.Combine(Path.GetDirectoryName(original)!, $"{destination.Catalog}-{moves.Count}{Path.GetExtension(original)}");
                moves.Add($"MOVE {Quote(logical)} TO {Quote(path)}");
            }
        }
        Assert.NotEmpty(moves);
        command.CommandText = "SELECT DB_ID(@target)";
        command.Parameters.AddWithValue("@target", destination.Catalog);
        Assert.Equal(DBNull.Value, await command.ExecuteScalarAsync());
        command.CommandText = $"RESTORE DATABASE [{destination.Catalog}] FROM DISK=@path WITH CHECKSUM, {string.Join(", ", moves)}";
        await command.ExecuteNonQueryAsync();

        await destination.VerifyCatalogAsync();
        await using var restored = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(destination.ConnectionString).Options);
        var rows = await restored.TicketAttachments.AsNoTracking().OrderBy(item => item.Id).ToListAsync();
        Assert.Equal(metadata.OrderBy(item => item.Id).Select(item => item.Id), rows.Select(item => item.Id));
        foreach (var file in rows)
        {
            await using var bytes = File.OpenRead(Path.Combine(snapshotStorage, file.StoredFileName));
            Assert.Equal(file.FileSize, bytes.Length);
            Assert.Equal(file.SHA256Hash, Convert.ToHexString(await SHA256.HashDataAsync(bytes)));
        }
        Assert.Contains(rows, file => file.StoredFileName == fixtureName);
        // Keep the backup, restored catalog and copied files for review.
    }

    private static string Quote(string value) => "N'" + value.Replace("'", "''") + "'";
}
