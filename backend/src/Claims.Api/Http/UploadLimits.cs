namespace Claims.Api.Http;

public static class UploadLimits
{
    /// <summary>The largest accepted file (DocumentRules.MaxBytes, 20 MB) plus room for the multipart envelope.</summary>
    public const long MaxRequestBytes = (20 + 1) * 1024 * 1024;
}
