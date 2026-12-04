using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace ITSupportAPI.Data;

internal sealed partial record TestIsolation(string ConnectionString, string Catalog)
{
    public const string EnvironmentName = "Testing";
    public const string ConnectionVariable = "IT_SUPPORT_TEST_SQL";

    public string StoragePath => Path.Combine(Path.GetTempPath(), "it-support-isolated-tests", Catalog);

    public void PrepareStorage(string contentRoot, string? configuredStorage)
    {
        var productionRoot = string.IsNullOrWhiteSpace(configuredStorage)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITSupportSystem")
            : configuredStorage;
        var fileRoot = Path.GetFullPath(Path.Combine(StoragePath, ".attachment-storage"));
        if (Overlaps(fileRoot, contentRoot) || Overlaps(fileRoot, productionRoot))
            throw new InvalidOperationException("The isolated test storage overlaps application storage.");

        RejectLinkedDirectories(fileRoot);
        Directory.CreateDirectory(fileRoot);
        RejectLinkedDirectories(fileRoot);
    }

    private static bool Overlaps(string first, string second) => Contains(first, second) || Contains(second, first);

    private static bool Contains(string parent, string path)
    {
        var relative = Path.GetRelativePath(parent, path);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    private static void RejectLinkedDirectories(string path)
    {
        for (DirectoryInfo? folder = new(path); folder is not null; folder = folder.Parent)
        {
            try
            {
                if (File.GetAttributes(folder.FullName).HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException("Links are not permitted in isolated test storage.");
            }
            catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException) { }
        }
    }

    public static TestIsolation Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException("Testing requires an explicit isolated SQL Server connection.");

        SqlConnectionStringBuilder connection;
        try { connection = new SqlConnectionStringBuilder(value); }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("The test SQL Server connection is invalid.");
        }

        if (string.IsNullOrWhiteSpace(connection.DataSource) || !TestCatalog().IsMatch(connection.InitialCatalog) ||
            !string.IsNullOrEmpty(connection.AttachDBFilename) || !string.IsNullOrEmpty(connection.FailoverPartner) ||
            connection.UserInstance)
        {
            throw new InvalidOperationException("Testing requires a named ITSupport_Test_<32 hex> catalog and a direct SQL Server connection.");
        }

        return new TestIsolation(connection.ConnectionString, connection.InitialCatalog);
    }

    public async Task VerifyCatalogAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand("SELECT DB_NAME()", connection);
            var actual = await command.ExecuteScalarAsync(cancellationToken) as string;
            if (!string.Equals(actual, Catalog, StringComparison.Ordinal))
                throw new InvalidOperationException("The connected test catalog does not match the configured test catalog.");
        }
        catch (SqlException)
        {
            throw new InvalidOperationException("The isolated test catalog could not be verified.");
        }
    }

    [GeneratedRegex(@"\AITSupport_Test_[0-9a-f]{32}\z", RegexOptions.CultureInvariant)]
    private static partial Regex TestCatalog();
}
