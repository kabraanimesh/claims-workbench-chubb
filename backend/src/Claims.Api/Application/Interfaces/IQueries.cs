using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Domain.Rules;
using Claims.Models.Entities;
using Claims.Models.Enums;

namespace Claims.Api.Application.Interfaces;

// Read-side ports: projections straight from SQL for lists, so a caseload page is one query, not N aggregates.
// They return flat rows; services map rows to DTOs (Application/Mapping).

public sealed record CaseloadCriteria(
    Guid UserId,
    UserRole Role,
    CaseloadView View,
    IReadOnlyCollection<ClaimStatus> Statuses,
    IReadOnlyCollection<ClaimPriority> Priorities,
    LineOfBusiness? LineOfBusiness,
    SlaState? Sla,
    string? Search,
    CaseloadSortField SortBy,
    SortDirection Direction,
    int Page,
    int PageSize,
    DateTimeOffset Now);

public sealed record CaseloadRow(
    Guid Id,
    string ClaimNumber,
    string PolicyholderName,
    string PolicyNumber,
    LineOfBusiness LineOfBusiness,
    LossCause? LossCause,
    string? InsuredItem,
    ClaimStatus Status,
    PendingWith PendingWith,
    ClaimPriority Priority,
    DateTimeOffset ReportedAt,
    DateTimeOffset SlaDueAt,
    DateTimeOffset UpdatedAt,
    string Currency,
    decimal Outstanding,
    bool HasPendingReserve,
    string AssignedAdjusterName);

public sealed record CaseloadCounts(int MyActions, int WaitingOnOthers, int All);

public sealed record CaseloadResult(IReadOnlyList<CaseloadRow> Rows, int TotalCount, CaseloadCounts Counts);

public sealed record ReserveLedgerRow(
    Guid Id, ReserveCategory Category, decimal AmountDelta, decimal ResultingAmount, string Currency, ReserveStatus Status, string Reason,
    Guid RequestedById, string RequestedByName, DateTimeOffset RequestedAt, Guid? DecidedById, string? DecidedByName,
    DateTimeOffset? DecidedAt, string? DecisionNote);

public sealed record DocumentRow(
    Guid Id, Guid ClaimId, DocumentCategory Category, string FileName, string ContentType, long SizeBytes, string Sha256,
    DocumentStatus Status, Guid UploadedById, string UploadedByName, DateTimeOffset UploadedAt);

public sealed record NoteRow(Guid Id, Guid ClaimId, string Body, Guid CreatedById, string CreatedByName, DateTimeOffset CreatedAt);

/// <param name="RecipientName">The repairer of the message's assignment.</param>
public sealed record MessageRow(Message Message, string? CreatedByName, string? RecipientName);

public interface IClaimQueries
{
    /// <summary>The claim's messages, oldest first, with their delivery attempts.</summary>
    Task<IReadOnlyList<MessageRow>> GetMessagesAsync(Guid claimId, int take, CancellationToken cancellationToken);

    Task<CaseloadResult> GetCaseloadAsync(CaseloadCriteria criteria, CancellationToken cancellationToken);

    /// <summary>The claim's notes, newest first.</summary>
    Task<IReadOnlyList<NoteRow>> GetNotesAsync(Guid claimId, int take, CancellationToken cancellationToken);

    /// <summary>The claim's documents, newest first, optionally one category.</summary>
    Task<IReadOnlyList<DocumentRow>> GetDocumentsAsync(Guid claimId, DocumentCategory? category, int take, CancellationToken cancellationToken);

    /// <summary>The claim's reserve ledger, newest first, with requester and decider names.</summary>
    Task<IReadOnlyList<ReserveLedgerRow>> GetReserveLedgerAsync(Guid claimId, int take, CancellationToken cancellationToken);
}

public sealed record TimelineCursor(DateTimeOffset OccurredAt, long Id);

public sealed record TimelineRow(
    long Id,
    DateTimeOffset OccurredAt,
    Guid? ActorId,
    string? ActorName,
    string? ActorRole,
    string Action,
    string EntityType,
    string EntityId,
    string? Reason,
    string? Before,
    string? After);

public interface ITimelineQueries
{
    /// <summary>Newest first, strictly older than <paramref name="before"/> when given.</summary>
    Task<IReadOnlyList<TimelineRow>> GetAsync(Guid claimId, TimelineCursor? before, int take, CancellationToken cancellationToken);
}
