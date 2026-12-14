using Claims.Api.Application.Dtos.Common;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Documents;

public sealed record DocumentDto(
    Guid Id,
    Guid ClaimId,
    DocumentCategory Category,
    string FileName,
    string ContentType,
    long SizeBytes,
    string Sha256,
    DocumentStatus Status,
    bool CanPreview,
    UserSummaryDto UploadedBy,
    DateTimeOffset UploadedAt);

public sealed record DocumentListQueryDto(DocumentCategory? Category = null);

/// <summary>A file to store. <paramref name="Content"/> must be seekable (it is read twice: hash, then store).</summary>
public sealed record DocumentUploadDto(DocumentCategory? Category, string? FileName, long Length, Stream Content);

/// <param name="Replayed">True when the Idempotency-Key matched an earlier upload, which is returned unchanged.</param>
public sealed record UploadedDocumentDto(DocumentDto Document, bool Replayed);

/// <summary>A short-lived direct link to the file.</summary>
public sealed record DocumentLinkDto(Uri Url, DateTimeOffset ExpiresAt);
