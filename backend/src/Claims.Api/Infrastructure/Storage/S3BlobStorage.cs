using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Claims.Api.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Claims.Api.Infrastructure.Storage;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>S3-compatible endpoint, e.g. http://localhost:9000 for MinIO. Leave empty for AWS S3 itself.</summary>
    public string? ServiceUrl { get; set; }

    /// <summary>
    /// Endpoint the browser uses for download links, when it differs from <see cref="ServiceUrl"/> (e.g. the API talks
    /// to "minio:9000" inside Docker but browsers reach it as "localhost:9000").
    /// </summary>
    public string? PublicUrl { get; set; }

    public string Region { get; set; } = "us-east-1";
    public string? AccessKey { get; set; }
    public string? SecretKey { get; set; }
    public string Bucket { get; set; } = "claim-documents";
}

/// <summary>S3 API client for MinIO locally and any S3-compatible store in production (ADR 0008).</summary>
internal sealed partial class S3BlobStorage : IBlobStorage, IDisposable
{
    private readonly StorageOptions _options;
    private readonly AmazonS3Client _client;
    private readonly AmazonS3Client _signer;
    private readonly ILogger<S3BlobStorage> _logger;

    public S3BlobStorage(IOptions<StorageOptions> options, ILogger<S3BlobStorage> logger)
    {
        _options = options.Value;
        _logger = logger;
        if (string.IsNullOrWhiteSpace(_options.AccessKey) || string.IsNullOrWhiteSpace(_options.SecretKey))
        {
            throw new InvalidOperationException($"Document storage is not configured: set {StorageOptions.SectionName}:AccessKey and :SecretKey.");
        }
        var credentials = new BasicAWSCredentials(_options.AccessKey, _options.SecretKey);
        _client = new AmazonS3Client(credentials, Config(_options.ServiceUrl));
        // Links are signed for the host the browser will use; signing needs no network call.
        _signer = string.IsNullOrWhiteSpace(_options.PublicUrl) ? _client : new AmazonS3Client(credentials, Config(_options.PublicUrl));
    }

    private AmazonS3Config Config(string? serviceUrl)
    {
        var config = new AmazonS3Config
        {
            AuthenticationRegion = _options.Region,
            // MinIO and most S3-compatible stores want path-style URLs and only the checksums S3 requires.
            ForcePathStyle = true,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        if (!string.IsNullOrWhiteSpace(serviceUrl)) config.ServiceURL = serviceUrl;
        else config.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(_options.Region);
        return config;
    }

    public async Task PutAsync(string key, Stream content, long length, string contentType, CancellationToken cancellationToken)
    {
        var request = new PutObjectRequest
        {
            BucketName = _options.Bucket,
            Key = key,
            InputStream = content,
            AutoCloseStream = false,
            ContentType = contentType,
            UseChunkEncoding = false,
        };
        request.Headers.ContentLength = length;
        await _client.PutObjectAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await _client.DeleteObjectAsync(_options.Bucket, key, cancellationToken).ConfigureAwait(false);
        }
        catch (AmazonServiceException ex)
        {
            LogDeleteFailed(ex, key);
        }
    }

    public async Task<Uri> GetDownloadUrlAsync(string key, string fileName, string contentType, bool inline, TimeSpan lifetime)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.Bucket,
            Key = key,
            Verb = HttpVerb.GET,
            Expires = DateTime.UtcNow.Add(lifetime),
            Protocol = (_options.PublicUrl ?? _options.ServiceUrl)?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true ? Protocol.HTTP : Protocol.HTTPS,
        };
        request.ResponseHeaderOverrides.ContentType = contentType;
        request.ResponseHeaderOverrides.ContentDisposition = ContentDisposition(fileName, inline);
        return new Uri(await _signer.GetPreSignedURLAsync(request).ConfigureAwait(false));
    }

    /// <summary>RFC 6266: an ASCII fallback name plus the exact UTF-8 name.</summary>
    internal static string ContentDisposition(string fileName, bool inline)
    {
        var ascii = new string(fileName.Select(c => c is >= ' ' and < (char)127 && c is not '"' and not '\\' ? c : '_').ToArray());
        return $"{(inline ? "inline" : "attachment")}; filename=\"{ascii}\"; filename*=UTF-8''{Uri.EscapeDataString(fileName)}";
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete blob {Key}; the orphan sweep will remove it")]
    private partial void LogDeleteFailed(Exception exception, string key);

    public void Dispose()
    {
        if (!ReferenceEquals(_signer, _client)) _signer.Dispose();
        _client.Dispose();
    }
}
