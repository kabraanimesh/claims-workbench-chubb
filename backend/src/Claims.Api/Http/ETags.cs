using System.Globalization;

namespace Claims.Api.Http;

/// <summary>Claim version ⇄ ETag / If-Match (optimistic concurrency, DESIGN §4.1).</summary>
public static class ETags
{
    public static string For(int version) => string.Create(CultureInfo.InvariantCulture, $"\"{version}\"");

    /// <summary>Null when If-Match is absent (→ 428); -1 when present but not one of our ETags (→ 412).</summary>
    public static int? ParseIfMatch(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var raw = request.Headers.IfMatch.ToString().Trim();
        if (raw.Length == 0) return null;
        if (raw.StartsWith("W/", StringComparison.Ordinal)) raw = raw[2..];
        return int.TryParse(raw.Trim('"'), NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : -1;
    }
}
