using Claims.Api.Application.Dtos.Common;
using Claims.Api.Application.Dtos.Documents;
using Claims.Api.Application.Interfaces;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;

namespace Claims.Api.Application.Mapping;

internal static class DocumentMapping
{
    public static DocumentDto ToDto(DocumentRow d) => new(
        d.Id, d.ClaimId, d.Category, d.FileName, d.ContentType, d.SizeBytes, d.Sha256, d.Status,
        DocumentRules.CanPreview(d.ContentType), new UserSummaryDto(d.UploadedById, d.UploadedByName), d.UploadedAt);

    public static DocumentDto ToDto(Document d, string uploaderName) => new(
        d.Id, d.ClaimId, d.Category, d.FileName, d.ContentType, d.SizeBytes, d.Sha256, d.Status,
        DocumentRules.CanPreview(d.ContentType), new UserSummaryDto(d.UploadedById, uploaderName), d.UploadedAt);
}
