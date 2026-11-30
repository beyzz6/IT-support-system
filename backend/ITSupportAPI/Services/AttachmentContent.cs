using System.Globalization;
using System.Text;

namespace ITSupportAPI.Services;

internal static class AttachmentContent
{
    private static readonly HashSet<string> DisallowedSegments = new(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "com", "scr", "msi", "msp", "bat", "cmd", "ps1", "psm1", "dll", "sys", "vbs", "vbe",
        "js", "jse", "mjs", "hta", "html", "htm", "xhtml", "svg", "svgz", "lnk", "url", "reg", "jar",
        "zip", "rar", "7z", "tar", "gz", "bz2", "xz", "iso", "php", "asp", "aspx", "sh", "py"
    };

    public static (string Name, string Type) Describe(IFormFile file)
    {
        var name = file.FileName.Normalize(NormalizationForm.FormC);
        if (name.Length is < 3 or > 180 || name != name.Trim() || name.StartsWith('.') ||
            name.Any(c => char.IsControl(c) || char.GetUnicodeCategory(c) == UnicodeCategory.Format ||
                "<>:\"/\\|?*".Contains(c)))
            throw new AttachmentValidationException("Invalid file name.");

        var parts = name.Split('.');
        if (parts.Length < 2 || parts.Any(part => part.Length == 0 || part != part.Trim()) ||
            parts.Skip(1).SkipLast(1).Any(DisallowedSegments.Contains))
            throw new AttachmentValidationException("Invalid file extension.");

        var type = parts[^1].ToLowerInvariant() switch
        {
            "png" => "image/png",
            "jpg" or "jpeg" => "image/jpeg",
            "pdf" => "application/pdf",
            "txt" or "log" => "text/plain",
            _ => throw new AttachmentValidationException("File type is not allowed.")
        };
        var supplied = file.ContentType.Split(';', 2)[0].Trim();
        if (!string.Equals(type, supplied, StringComparison.OrdinalIgnoreCase) &&
            !(type == "text/plain" && (supplied.Length == 0 || supplied.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase))))
            throw new AttachmentValidationException("Content type does not match the file extension.");

        return (name, type);
    }

    public static async Task CheckAsync(Stream file, string type, CancellationToken cancellationToken)
    {
        if (type == "text/plain")
        {
            await CheckTextAsync(file, cancellationToken);
            return;
        }

        var start = new byte[(int)Math.Min(file.Length, 16)];
        await file.ReadExactlyAsync(start, cancellationToken);
        var tail = new byte[(int)Math.Min(file.Length, 1024)];
        file.Position = file.Length - tail.Length;
        await file.ReadExactlyAsync(tail, cancellationToken);

        var valid = type switch
        {
            "image/png" => file.Length >= 45 &&
                start.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82 }) &&
                tail.AsSpan().EndsWith(new byte[] { 0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130 }),
            "image/jpeg" => file.Length >= 8 && start.AsSpan().StartsWith(new byte[] { 255, 216, 255 }) &&
                tail.AsSpan().EndsWith(new byte[] { 255, 217 }),
            "application/pdf" => IsPdf(start, tail),
            _ => false
        };
        if (!valid) throw new AttachmentValidationException("File signature does not match the file type.");
    }

    private static bool IsPdf(byte[] start, byte[] tail)
    {
        if (start.Length < 9 || !start.AsSpan().StartsWith("%PDF-"u8) ||
            start[6] != '.' || start[8] is not (10 or 13) ||
            !((start[5] == '1' && start[7] is >= (byte)'0' and <= (byte)'7') ||
              (start[5] == '2' && start[7] == '0'))) return false;

        var end = tail.Length;
        while (end > 0 && tail[end - 1] is 9 or 10 or 12 or 13 or 32) end--;
        return tail.AsSpan(0, end).EndsWith("%%EOF"u8);
    }

    private static async Task CheckTextAsync(Stream file, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(file, new UTF8Encoding(false, true), false, 4096, leaveOpen: true);
        var chars = new char[4096];
        var hasText = false;
        var first = true;
        try
        {
            int count;
            while ((count = await reader.ReadAsync(chars.AsMemory(), cancellationToken)) > 0)
            {
                for (var i = 0; i < count; i++)
                {
                    var c = chars[i];
                    if (first && c == '\uFEFF') { first = false; continue; }
                    first = false;
                    if (char.IsControl(c) && c is not ('\r' or '\n' or '\t'))
                        throw new AttachmentValidationException("Text files must contain valid UTF-8 text.");
                    if (!hasText && c == '<')
                        throw new AttachmentValidationException("Markup files are not allowed.");
                    hasText |= !char.IsWhiteSpace(c);
                }
            }
        }
        catch (DecoderFallbackException)
        {
            throw new AttachmentValidationException("Text files must contain valid UTF-8 text.");
        }
        if (!hasText) throw new AttachmentValidationException("The file is empty.");
    }
}

public sealed class AttachmentValidationException(string message) : Exception(message);
