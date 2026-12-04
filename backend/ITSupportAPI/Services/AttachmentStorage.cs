using System.Security.Cryptography;
using ITSupportAPI.Models;

namespace ITSupportAPI.Services;

public sealed class AttachmentStorage
{
    private readonly string root;
    private readonly ILogger<AttachmentStorage> logger;
    private readonly AttachmentScanner scanner;

    public AttachmentStorage(IWebHostEnvironment environment, IConfiguration configuration, ILogger<AttachmentStorage> logger,
        AttachmentScanner scanner)
    {
        this.logger = logger;
        this.scanner = scanner;
        var configured = configuration["Attachments:StoragePath"];
        var basePath = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ITSupportSystem")
            : configured;
        if (!Path.IsPathFullyQualified(basePath))
            throw new InvalidOperationException("Attachments:StoragePath must be an absolute private directory.");

        root = Path.GetFullPath(Path.Combine(basePath, ".attachment-storage"));
        if (IsInside(root, environment.ContentRootPath) ||
            IsInside(root, environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot")))
            throw new InvalidOperationException("Attachment storage must be outside the application and web root.");
    }

    internal void VerifyWritable()
    {
        CheckDirectory();
        Directory.CreateDirectory(root);
        using var probe = new FileStream(GetPath(Guid.NewGuid().ToString("N")), FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 4096, FileOptions.DeleteOnClose);
    }

    public async Task<(TicketAttachment Attachment, FileStream Lease)> StageAsync(IFormFile upload, CancellationToken cancellationToken)
    {
        if (upload.Length <= 0 || upload.Length > AttachmentService.MaxFileSize)
            throw new AttachmentValidationException("Files must be between 1 byte and 10 MiB.");
        var (name, type) = AttachmentContent.Describe(upload);
        CheckDirectory();
        Directory.CreateDirectory(root);
        var storedName = Guid.NewGuid().ToString("N");
        var path = GetPath(storedName);
        FileStream? output = null;
        try
        {
            output = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read, 65536, FileOptions.Asynchronous);
            using var input = upload.OpenReadStream();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[65536];
            long size = 0;
            int read;
            while ((read = await input.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
            {
                size += read;
                if (size > AttachmentService.MaxFileSize)
                    throw new AttachmentValidationException("Files must be at most 10 MiB.");
                hash.AppendData(buffer.AsSpan(0, read));
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            }
            if (size == 0 || size != upload.Length)
                throw new AttachmentValidationException("The file is empty or incomplete.");

            output.Position = 0;
            await AttachmentContent.CheckAsync(output, type, cancellationToken);
            await scanner.ScanAsync(output, cancellationToken);
            output.Flush(flushToDisk: true);
            return (new TicketAttachment
            {
                OriginalFileName = name, StoredFileName = storedName, ContentType = type,
                FileSize = size, SHA256Hash = Convert.ToHexString(hash.GetHashAndReset())
            }, output);
        }
        catch
        {
            if (output is not null)
            {
                await output.DisposeAsync();
                Delete(storedName);
            }
            throw;
        }
    }

    public async Task<Stream?> OpenVerifiedAsync(TicketAttachment attachment, CancellationToken cancellationToken)
    {
        try
        {
            await using var file = new FileStream(GetPath(attachment.StoredFileName), FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, 65536, FileOptions.Asynchronous);
            if (attachment.FileSize <= 0 || attachment.FileSize > AttachmentService.MaxFileSize ||
                file.Length != attachment.FileSize || attachment.SHA256Hash.Length != 64 ||
                !attachment.SHA256Hash.All(Uri.IsHexDigit)) return null;

            var snapshot = new byte[(int)attachment.FileSize];
            await file.ReadExactlyAsync(snapshot, cancellationToken);
            var expected = Convert.FromHexString(attachment.SHA256Hash);
            var actual = SHA256.HashData(snapshot);
            if (file.Length != attachment.FileSize || !CryptographicOperations.FixedTimeEquals(expected, actual))
            {
                logger.LogWarning("Attachment integrity verification rejected a stored file.");
                return null;
            }
            return new MemoryStream(snapshot, writable: false);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or EndOfStreamException)
        {
            return null;
        }
    }

    public void Delete(string name)
    {
        try { File.Delete(GetPath(name)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Attachment cleanup deferred ({ErrorType}).", ex.GetType().Name);
        }
    }

    public IEnumerable<string> CleanupCandidates(DateTime olderThan)
    {
        CheckDirectory();
        if (!Directory.Exists(root)) yield break;
        foreach (var path in Directory.EnumerateFiles(root))
        {
            var name = Path.GetFileName(path);
            if (!IsStorageName(name) || File.GetLastWriteTimeUtc(path) >= olderThan) continue;
            if (CanClean(name)) yield return name;
        }
    }

    private bool CanClean(string name)
    {
        try
        {
            using var file = new FileStream(GetPath(name), FileMode.Open, FileAccess.Read, FileShare.None);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private string GetPath(string name)
    {
        if (!IsStorageName(name)) throw new IOException("Invalid attachment storage identifier.");
        CheckDirectory();
        var path = Path.Combine(root, name);
        RejectLink(path);
        return path;
    }

    private void CheckDirectory()
    {
        for (DirectoryInfo? folder = new(root); folder is not null; folder = folder.Parent)
            RejectLink(folder.FullName);
    }

    private static void RejectLink(string path)
    {
        try
        {
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Links are not permitted in attachment storage.");
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { }
    }

    private static bool IsStorageName(string value) =>
        Guid.TryParseExact(value, "N", out var id) && id.ToString("N") == value;

    private static bool IsInside(string path, string parent)
    {
        var relative = Path.GetRelativePath(parent, path);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }
}
