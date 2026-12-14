using System.Security.Cryptography;
using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Documents;
using Claims.Api.Application.Interfaces;
using Claims.Api.Application.Mapping;
using Claims.Api.Application.Security;
using Claims.Api.Domain.Events;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Services.Documents;

public interface IDocumentService
{
    Task<Result<IReadOnlyList<DocumentDto>>> GetListAsync(Guid claimId, DocumentListQueryDto query, CancellationToken cancellationToken);

    /// <param name="idempotencyKey">From the <c>Idempotency-Key</c> header; a repeat returns the first upload.</param>
    Task<Result<UploadedDocumentDto>> UploadAsync(Guid claimId, DocumentUploadDto upload, string? idempotencyKey, CancellationToken cancellationToken);

    Task<Result<DocumentLinkDto>> GetLinkAsync(Guid documentId, bool inline, CancellationToken cancellationToken);
}

/// <summary>
/// Claim documents (ADR 0008): the binary goes to object storage first, then the metadata row with its audit entry
/// and outbox event in one transaction. If that save fails the blob is deleted; anything left behind is an orphan
/// for the cleanup sweep, never a row pointing at nothing.
/// </summary>
internal sealed class DocumentService(
    IClaimRepository claims,
    IDocumentRepository documents,
    IClaimQueries queries,
    IBlobStorage storage,
    IUnitOfWork unitOfWork,
    IOutbox outbox,
    IRequestContext caller,
    IClock clock) : IDocumentService
{
    public const int MaxDocuments = 500;
    public const int MaxIdempotencyKeyLength = 100;
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(5);

    public async Task<Result<IReadOnlyList<DocumentDto>>> GetListAsync(Guid claimId, DocumentListQueryDto query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");
        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (query.Category is { } c && !Enum.IsDefined(c)) return FieldError("document.category", "category", "Unknown document category.");

        var rows = await queries.GetDocumentsAsync(claimId, query.Category, MaxDocuments, cancellationToken).ConfigureAwait(false);
        return rows.Select(DocumentMapping.ToDto).ToList();
    }

    public async Task<Result<UploadedDocumentDto>> UploadAsync(
        Guid claimId, DocumentUploadDto upload, string? idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (caller.UserId is not { } userId) return Error.Unauthorized("Sign in required.");

        var access = await claims.GetAccessInfoAsync(claimId, cancellationToken).ConfigureAwait(false);
        if (access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Claim", claimId);
        if (!ClaimAccess.CanWork(caller, access.AssignedAdjusterId)) return Error.Forbidden(ClaimMapping.NotAssignedReason);

        var key = idempotencyKey?.Trim();
        if (string.IsNullOrEmpty(key) || key.Length > MaxIdempotencyKeyLength)
        {
            return FieldError("document.idempotency_key", "Idempotency-Key",
                $"Send an Idempotency-Key header (1–{MaxIdempotencyKeyLength} characters) so a retried upload isn't stored twice.");
        }
        // Keys are namespaced by user: one person's key can never collide with or reveal another's upload.
        var scopedKey = $"{userId:N}:{key}";
        if (await documents.FindByIdempotencyKeyAsync(scopedKey, cancellationToken).ConfigureAwait(false) is { } earlier)
        {
            return earlier.ClaimId == claimId
                ? new UploadedDocumentDto(DocumentMapping.ToDto(earlier, caller.DisplayName ?? "Unknown user"), Replayed: true)
                : Error.Conflict("document.idempotency_key_reused", "This Idempotency-Key was already used for an upload to another claim.");
        }

        if (upload.Category is not { } category || !Enum.IsDefined(category))
        {
            return FieldError("document.category", "category", "Choose what kind of document this is.");
        }
        if (!upload.Content.CanSeek) throw new ArgumentException("Upload content must be seekable.", nameof(upload));

        var header = new byte[DocumentRules.HeaderLength];
        var headerLength = await upload.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken).ConfigureAwait(false);
        var (accepted, problem) = DocumentRules.Check(upload.FileName, upload.Length, header.AsMemory(0, headerLength));
        if (problem is not null) return FieldError(problem.Code, "file", problem.Message);

        upload.Content.Position = 0;
        var sha256 = Convert.ToHexStringLower(await SHA256.HashDataAsync(upload.Content, cancellationToken).ConfigureAwait(false));
        upload.Content.Position = 0;

        var document = new Document
        {
            ClaimId = claimId,
            Category = category,
            FileName = accepted!.FileName,
            ContentType = accepted.ContentType,
            SizeBytes = upload.Length,
            Sha256 = sha256,
            Status = DocumentStatus.Available,
            UploadedById = userId,
            UploadedAt = clock.UtcNow,
            IdempotencyKey = scopedKey,
            StorageKey = string.Empty,
        };
        document.StorageKey = $"claims/{claimId:N}/{document.Id:N}";

        await storage.PutAsync(document.StorageKey, upload.Content, upload.Length, document.ContentType, cancellationToken).ConfigureAwait(false);
        documents.Add(document);
        outbox.Enqueue(new DocumentUploaded(document.Id, claimId));
        try
        {
            await unitOfWork.SaveChangesAsync(new AuditInfo("DocumentUploaded"), cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await storage.DeleteAsync(document.StorageKey, CancellationToken.None).ConfigureAwait(false);
            throw;
        }

        return new UploadedDocumentDto(DocumentMapping.ToDto(document, caller.DisplayName ?? "Unknown user"), Replayed: false);
    }

    public async Task<Result<DocumentLinkDto>> GetLinkAsync(Guid documentId, bool inline, CancellationToken cancellationToken)
    {
        if (caller.UserId is null) return Error.Unauthorized("Sign in required.");
        var document = await documents.GetAsync(documentId, cancellationToken).ConfigureAwait(false);
        var access = document is null ? null : await claims.GetAccessInfoAsync(document.ClaimId, cancellationToken).ConfigureAwait(false);
        if (document is null || access is null || !ClaimAccess.CanRead(caller, access)) return Error.NotFound("Document", documentId);
        if (document.Status == DocumentStatus.Quarantined)
        {
            return Error.Conflict("document.quarantined", "This document is quarantined and can't be downloaded.");
        }

        // Only types a browser shows safely are opened in place; everything else downloads.
        var showInline = inline && DocumentRules.CanPreview(document.ContentType);
        var url = await storage.GetDownloadUrlAsync(document.StorageKey, document.FileName, document.ContentType, showInline, LinkLifetime).ConfigureAwait(false);
        return new DocumentLinkDto(url, clock.UtcNow.Add(LinkLifetime));
    }

    private static Error FieldError(string code, string field, string message) =>
        Error.Validation(code, message, new Dictionary<string, string[]> { [field] = [message] });
}
