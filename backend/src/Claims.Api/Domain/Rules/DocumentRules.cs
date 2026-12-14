using System.Text;

namespace Claims.Api.Domain.Rules;

public sealed record AcceptedFile(string FileName, string ContentType, bool CanPreview);

/// <summary>
/// What may be uploaded: an allow-list by extension, a size cap, and a check that the first bytes match the
/// extension, so a renamed executable isn't stored as a "photo". The content type stored is the server's, not
/// what the browser claimed.
/// </summary>
public static class DocumentRules
{
    public const long MaxBytes = 20 * 1024 * 1024;
    public const int MaxFileNameLength = 200;

    /// <summary>Bytes needed from the start of a file to check its signature.</summary>
    public const int HeaderLength = 12;

    private sealed record Kind(string ContentType, bool CanPreview, Func<ReadOnlyMemory<byte>, bool> Matches);

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04];

    private static bool StartsWith(ReadOnlyMemory<byte> header, byte[] signature) => header.Span.StartsWith(signature);

    private static bool IsWebp(ReadOnlyMemory<byte> header) =>
        header.Length >= 12 && header.Span[..4].SequenceEqual("RIFF"u8) && header.Span[8..12].SequenceEqual("WEBP"u8);

    // Plain text and e-mail have no signature; refuse binary content (a NUL byte in the first bytes).
    private static bool IsText(ReadOnlyMemory<byte> header) => !header.Span.Contains((byte)0);

    private static readonly Dictionary<string, Kind> Kinds = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new("image/jpeg", true, h => StartsWith(h, Jpeg)),
        [".jpeg"] = new("image/jpeg", true, h => StartsWith(h, Jpeg)),
        [".png"] = new("image/png", true, h => StartsWith(h, Png)),
        [".webp"] = new("image/webp", true, IsWebp),
        [".pdf"] = new("application/pdf", true, h => StartsWith(h, Pdf)),
        [".docx"] = new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", false, h => StartsWith(h, Zip)),
        [".xlsx"] = new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", false, h => StartsWith(h, Zip)),
        [".txt"] = new("text/plain", false, IsText),
        [".eml"] = new("message/rfc822", false, IsText),
    };

    public static IReadOnlyCollection<string> AllowedExtensions => Kinds.Keys;

    public static bool CanPreview(string contentType) =>
        Kinds.Values.Any(k => k.CanPreview && string.Equals(k.ContentType, contentType, StringComparison.Ordinal));

    public static (AcceptedFile? File, DomainError? Error) Check(string? fileName, long length, ReadOnlyMemory<byte> header)
    {
        var name = CleanFileName(fileName);
        if (name.Length == 0) return (null, new DomainError("document.name_missing", "The file needs a name."));
        if (length <= 0) return (null, new DomainError("document.empty", "The file is empty."));
        if (length > MaxBytes) return (null, new DomainError("document.too_large", $"Files are limited to {MaxBytes / (1024 * 1024)} MB."));

        var extension = Path.GetExtension(name);
        if (!Kinds.TryGetValue(extension, out var kind))
        {
            return (null, new DomainError("document.type_not_allowed",
                $"That file type isn't accepted. Use one of: {string.Join(", ", Kinds.Keys.Select(k => k.TrimStart('.')).Distinct())}."));
        }
        if (!kind.Matches(header))
        {
            return (null, new DomainError("document.content_mismatch", $"The file's contents don't match its {extension} extension."));
        }
        return (new AcceptedFile(name, kind.ContentType, kind.CanPreview), null);
    }

    /// <summary>The name without any path, control characters or surrounding spaces, shortened but keeping its extension.</summary>
    public static string CleanFileName(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return string.Empty;
        var name = fileName.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var cleaned = new StringBuilder(name.Length);
        foreach (var c in name.Where(c => !char.IsControl(c) && c != '"'))
        {
            cleaned.Append(c);
        }
        name = cleaned.ToString().Trim().Trim('.');
        if (name.Length <= MaxFileNameLength) return name;
        var extension = Path.GetExtension(name);
        return name[..(MaxFileNameLength - extension.Length)] + extension;
    }
}
