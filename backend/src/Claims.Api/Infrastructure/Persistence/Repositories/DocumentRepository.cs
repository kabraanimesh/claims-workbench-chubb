using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Infrastructure.Persistence.Repositories;

internal sealed class DocumentRepository(ClaimsDbContext db) : IDocumentRepository
{
    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.Id == id, cancellationToken);

    public Task<Document?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        db.Documents.AsNoTracking().SingleOrDefaultAsync(d => d.IdempotencyKey == idempotencyKey, cancellationToken);

    public void Add(Document document) => db.Documents.Add(document);
}
