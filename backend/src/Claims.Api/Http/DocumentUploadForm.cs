using Claims.Models.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Claims.Api.Http;

/// <summary>The multipart form for a document upload: the file and what kind of document it is.</summary>
public sealed class DocumentUploadForm
{
    [FromForm(Name = "file")]
    public IFormFile? File { get; set; }

    [FromForm(Name = "category")]
    public DocumentCategory? Category { get; set; }
}
