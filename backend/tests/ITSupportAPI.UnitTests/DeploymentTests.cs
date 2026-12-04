using System.Net;
using System.Net.Sockets;
using ITSupportAPI.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace ITSupportAPI.UnitTests;

public class DeploymentTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("Server=invalid;Database=Dedicated;Encrypt=False")]
    [InlineData("Server=invalid;Database=Dedicated;Encrypt=True;TrustServerCertificate=True")]
    [InlineData("Server=invalid;Database=ITSupportDB;Encrypt=True")]
    public void Production_rejects_missing_or_unsafe_database_configuration(string? connection)
    {
        var environment = new Microsoft.Extensions.Hosting.Internal.HostingEnvironment { EnvironmentName = "Production" };
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection
        }).Build();
        Assert.Throws<InvalidOperationException>(() => DeploymentConfiguration.Connection(config, environment, null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Scanner_uncertainty_rejects_upload_and_removes_the_staged_file(bool stall)
    {
        using var temporary = new TestStorageDirectory();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var server = RespondAsync(listener, stall, limit.Token);
        var environment = new TestWebEnvironment();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Attachments:StoragePath"] = temporary.Path,
            ["Attachments:ClamAvPort"] = ((IPEndPoint)listener.LocalEndpoint).Port.ToString(),
        }).Build();
        var storage = new AttachmentStorage(environment, config, NullLogger<AttachmentStorage>.Instance,
            new AttachmentScanner(environment, config));
        using var bytes = new MemoryStream("synthetic attachment"u8.ToArray());
        var file = new FormFile(bytes, 0, bytes.Length, "file", "test.txt")
        {
            Headers = new HeaderDictionary(), ContentType = "text/plain",
        };

        try
        {
            await Assert.ThrowsAsync<AttachmentScanUnavailableException>(() => storage.StageAsync(file, limit.Token));
            Assert.Empty(Directory.EnumerateFiles(System.IO.Path.Combine(temporary.Path, ".attachment-storage")));
            await server;
        }
        finally
        {
            await limit.CancelAsync();
        }
    }

    private static async Task RespondAsync(TcpListener listener, bool stall, CancellationToken cancellationToken)
    {
        using var connection = await listener.AcceptTcpClientAsync(cancellationToken);
        var stream = connection.GetStream();
        var request = new byte["zINSTREAM\0"u8.Length + 4 + "synthetic attachment"u8.Length + 4];
        await stream.ReadExactlyAsync(request, cancellationToken);
        if (stall)
            Assert.Equal(0, await stream.ReadAsync(request, cancellationToken));
        else
            await stream.WriteAsync("stream: UNKNOWN\0"u8.ToArray(), cancellationToken);
    }

    private sealed class TestStorageDirectory : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("itsupport-scan-").FullName;

        public void Dispose()
        {
            var staged = System.IO.Path.Combine(Path, ".attachment-storage");
            if (Directory.Exists(staged)) Directory.Delete(staged);
            Directory.Delete(Path);
        }
    }

    private sealed class TestWebEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = typeof(DeploymentTests).Assembly.GetName().Name!;
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public string WebRootPath { get; set; } = System.IO.Path.Combine(AppContext.BaseDirectory, "wwwroot");
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
