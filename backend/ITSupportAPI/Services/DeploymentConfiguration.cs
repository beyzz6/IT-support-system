using System.Net;
using Microsoft.Data.SqlClient;

namespace ITSupportAPI.Services;

internal static class DeploymentConfiguration
{
    public static string? ReadSecret(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length is <= 0 or > 8192) throw new InvalidOperationException("A deployment secret file has an invalid size.");
            using var reader = new StreamReader(file);
            var value = reader.ReadToEnd().TrimEnd('\r', '\n');
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidOperationException("A deployment secret file is empty.");
            return value;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException("A deployment secret file could not be read.");
        }
    }

    public static string? Connection(IConfiguration config, IHostEnvironment environment, string? isolated)
    {
        if (isolated is not null) return isolated;
        var connection = ReadSecret(config["ConnectionStrings:DefaultConnectionFile"]) ?? config.GetConnectionString("DefaultConnection");
        if (!environment.IsProduction() && !environment.IsEnvironment("DockerDemo")) return connection;

        try
        {
            var sql = new SqlConnectionStringBuilder(connection);
            if (string.IsNullOrWhiteSpace(sql.DataSource) || string.IsNullOrWhiteSpace(sql.InitialCatalog) ||
                sql.InitialCatalog.Equals("ITSupportDB", StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrEmpty(sql.AttachDBFilename) || !string.IsNullOrEmpty(sql.FailoverPartner) ||
                sql.Encrypt == SqlConnectionEncryptOption.Optional)
                throw new InvalidOperationException("A dedicated encrypted deployment database is required.");
            if (environment.IsProduction() && sql.TrustServerCertificate)
                throw new InvalidOperationException("Production requires SQL Server certificate validation.");
            if (environment.IsEnvironment("DockerDemo") && (sql.DataSource != "sql" || sql.InitialCatalog != "ITSupport_Docker"))
                throw new InvalidOperationException("DockerDemo must use the Compose SQL service and its dedicated database.");
            return sql.ConnectionString;
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("The deployment SQL configuration is invalid.");
        }
    }

    public static IPAddress? Proxy(IConfiguration config, IHostEnvironment environment)
    {
        var address = config["Deployment:ProxyAddress"];
        if (string.IsNullOrWhiteSpace(address)) return null;
        if ((!environment.IsProduction() && !environment.IsEnvironment("DockerDemo")) || !IPAddress.TryParse(address, out var proxy))
            throw new InvalidOperationException("An explicit, trusted deployment proxy IP address is required.");
        return proxy;
    }
}
