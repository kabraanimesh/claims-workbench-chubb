using Claims.Api.Application.Common;
using Claims.Api.Application.Interfaces;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.UnitTests.Application.Fakes;

internal sealed class FakeCaller : IRequestContext
{
    public Guid? UserId { get; set; }
    public UserRole? Role { get; set; }
    public string? MarketCode { get; set; }
    public string? DisplayName { get; set; }
    public string CorrelationId { get; } = "test";
    public bool IsSystem => false;

    public static FakeCaller As(User user) => new() { UserId = user.Id, Role = user.Role, MarketCode = user.MarketCode, DisplayName = user.DisplayName };
}

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
}

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public List<AuditInfo?> Saves { get; } = [];
    public bool FailWithConcurrencyConflict { get; set; }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Save(null);

    public Task SaveChangesAsync(AuditInfo audit, CancellationToken cancellationToken = default) => Save(audit);

    private Task Save(AuditInfo? audit)
    {
        if (FailWithConcurrencyConflict) throw new ConcurrencyConflictException();
        Saves.Add(audit);
        return Task.CompletedTask;
    }
}

internal sealed class FakeOutbox : IOutbox
{
    public List<object> Events { get; } = [];

    public void Enqueue<TEvent>(TEvent integrationEvent) where TEvent : notnull => Events.Add(integrationEvent);
}

internal sealed class InMemoryUsers(params User[] users) : IUserRepository
{
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken) =>
        Task.FromResult(users.SingleOrDefault(u => u.Username == username));

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(users.SingleOrDefault(u => u.Id == id));
}

/// <summary>Read-side port for services whose tested paths never query.</summary>
internal sealed class NoQueries : IClaimQueries
{
    public Task<CaseloadResult> GetCaseloadAsync(CaseloadCriteria criteria, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<NoteRow>> GetNotesAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<ReserveLedgerRow>> GetReserveLedgerAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<DocumentRow>> GetDocumentsAsync(Guid claimId, DocumentCategory? category, int take, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<MessageRow>> GetMessagesAsync(Guid claimId, int take, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

internal sealed class InMemoryDocuments : IDocumentRepository
{
    public List<Document> Items { get; } = [];

    public Task<Document?> GetAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Items.SingleOrDefault(d => d.Id == id));

    public Task<Document?> FindByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(Items.SingleOrDefault(d => d.IdempotencyKey == idempotencyKey));

    public void Add(Document document) => Items.Add(document);
}

/// <summary>Object storage in a dictionary, with a record of deletions and the links it handed out.</summary>
internal sealed class FakeBlobStorage : IBlobStorage
{
    public Dictionary<string, byte[]> Blobs { get; } = [];
    public List<string> Deleted { get; } = [];
    public List<(string Key, bool Inline)> Links { get; } = [];

    public async Task PutAsync(string key, Stream content, long length, string contentType, CancellationToken cancellationToken)
    {
        using var copy = new MemoryStream();
        await content.CopyToAsync(copy, cancellationToken);
        Blobs[key] = copy.ToArray();
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken)
    {
        Blobs.Remove(key);
        Deleted.Add(key);
        return Task.CompletedTask;
    }

    public Task<Uri> GetDownloadUrlAsync(string key, string fileName, string contentType, bool inline, TimeSpan lifetime)
    {
        Links.Add((key, inline));
        return Task.FromResult(new Uri($"https://storage.test/{key}?inline={inline}"));
    }
}

internal sealed class InMemoryClaims(params Claim[] claims) : IClaimRepository
{
    public List<ClaimNote> AddedNotes { get; } = [];

    public Task<ClaimAccessInfo?> GetAccessInfoAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Find(id) is { } c ? new ClaimAccessInfo(c.Id, c.MarketCode, c.AssignedAdjusterId, c.AssignedAdjuster?.SupervisorId) : null);

    public Task<Claim?> GetDetailAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Find(id));

    public Task<Claim?> GetForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Find(id));

    public Task<Guid?> FindClaimIdForReserveAsync(Guid reserveTransactionId, CancellationToken cancellationToken) =>
        Task.FromResult(claims.FirstOrDefault(c => c.ReserveTransactions.Any(r => r.Id == reserveTransactionId))?.Id);

    public void AddNote(ClaimNote note) => AddedNotes.Add(note);

    public List<ReserveTransaction> AddedReserves { get; } = [];

    public void AddReserveChange(Claim claim, ReserveTransaction change)
    {
        claim.ReserveTransactions.Add(change);
        AddedReserves.Add(change);
    }

    private Claim? Find(Guid id) => claims.SingleOrDefault(c => c.Id == id);
}

internal sealed class InMemoryPartners(Claim claim, params Repairer[] repairers) : IPartnerRepository
{
    public List<Repairer> Repairers { get; } = [.. repairers];
    public List<RepairAssignment> Assignments { get; } = [];
    public List<Message> Messages { get; } = [];
    public List<MessageDeliveryAttempt> AddedAttempts { get; } = [];

    public Task<ClaimPartnerInfo?> GetClaimInfoAsync(Guid claimId, CancellationToken cancellationToken) =>
        Task.FromResult(claimId == claim.Id ? new ClaimPartnerInfo(claim.Id, claim.LineOfBusiness, claim.Status, claim.MarketCode, claim.Currency) : null);

    public Task<IReadOnlyList<Repairer>> ListRepairersAsync(RepairerSpecialism? specialism, string? marketCode, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Repairer>>(Repairers.Where(r => r.IsActive && (marketCode == null || r.MarketCode == marketCode)
            && (specialism == null || r.Specialism == specialism || r.Specialism == RepairerSpecialism.Both)).ToList());

    public Task<Repairer?> GetRepairerAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Repairers.SingleOrDefault(r => r.Id == id));

    public Task<RepairAssignment?> GetCurrentAssignmentAsync(Guid claimId, CancellationToken cancellationToken) =>
        Task.FromResult(Assignments.Where(a => a.ClaimId == claimId && a.Status != AssignmentStatus.Cancelled).OrderByDescending(a => a.AssignedAt).FirstOrDefault());

    public void AddAssignment(RepairAssignment assignment)
    {
        assignment.Repairer ??= Repairers.Single(r => r.Id == assignment.RepairerId);
        Assignments.Add(assignment);
    }

    public Task<Message?> GetMessageAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(Messages.SingleOrDefault(m => m.Id == id));

    public Task<Message?> FindMessageByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken) =>
        Task.FromResult(Messages.SingleOrDefault(m => m.IdempotencyKey == idempotencyKey));

    public void AddMessage(Message message)
    {
        message.Assignment ??= Assignments.SingleOrDefault(a => a.Id == message.AssignmentId);
        Messages.Add(message);
    }

    public void AddAttempt(MessageDeliveryAttempt attempt)
    {
        AddedAttempts.Add(attempt);
        Messages.Single(m => m.Id == attempt.MessageId).DeliveryAttempts.Add(attempt);
    }
}

internal sealed class FakeChannel : INotificationChannel
{
    public Queue<DeliveryResult> Results { get; } = new();
    public List<OutboundEmail> Sent { get; } = [];

    public Task<DeliveryResult> SendAsync(OutboundEmail email, CancellationToken cancellationToken)
    {
        Sent.Add(email);
        return Task.FromResult(Results.Count > 0 ? Results.Dequeue() : DeliveryResult.Success($"provider-{Sent.Count}"));
    }
}
