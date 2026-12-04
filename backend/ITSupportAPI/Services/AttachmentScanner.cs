using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ITSupportAPI.Services;

public sealed class AttachmentScanner(IHostEnvironment environment, IConfiguration configuration)
{
    public async Task ScanAsync(Stream file, CancellationToken cancellationToken)
    {
        var configuredPort = configuration["Attachments:ClamAvPort"];
        if (string.IsNullOrWhiteSpace(configuredPort) && !environment.IsProduction() && !environment.IsEnvironment("DockerDemo")) return;
        if (!int.TryParse(configuredPort, out var port) || port is < 1 or > 65535)
            throw new AttachmentScanUnavailableException();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var ct = timeout.Token;
        try
        {
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port, ct);
            await using var stream = client.GetStream();
            await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), ct);
            file.Position = 0;

            var buffer = new byte[65536];
            var length = new byte[4];
            int read;
            while ((read = await file.ReadAsync(buffer.AsMemory(), ct)) > 0)
            {
                BinaryPrimitives.WriteInt32BigEndian(length, read);
                await stream.WriteAsync(length, ct);
                await stream.WriteAsync(buffer.AsMemory(0, read), ct);
            }
            Array.Clear(length);
            await stream.WriteAsync(length, ct);

            // INSTREAM returns one NUL-terminated response. Oversized or ambiguous responses fail closed.
            var reply = new byte[1024];
            var size = 0;
            while (size < reply.Length)
            {
                read = await stream.ReadAsync(reply.AsMemory(size), ct);
                if (read == 0) break;
                var end = Array.IndexOf(reply, (byte)0, size, read);
                if (end >= 0)
                {
                    var result = Encoding.ASCII.GetString(reply, 0, end);
                    if (result == "stream: OK") return;
                    if (result.StartsWith("stream: ", StringComparison.Ordinal) && result.EndsWith(" FOUND", StringComparison.Ordinal))
                        throw new AttachmentValidationException("The file was rejected by the security scanner.");
                    break;
                }
                size += read;
            }
        }
        catch (Exception error) when (error is SocketException or IOException ||
            error is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new AttachmentScanUnavailableException();
        }
        throw new AttachmentScanUnavailableException();
    }
}

public sealed class AttachmentScanUnavailableException : Exception;
