using Claims.Api.Application.Dtos.Common;
using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.Api.Application.Dtos.Claims;

/// <summary>Caseload tabs. "My actions" = the ball is in the caller's court; "Waiting on others" = it isn't.</summary>
public enum CaseloadView { MyActions, WaitingOnOthers, All }

public enum CaseloadSortField { SlaDueAt, Priority, Status, ReportedAt, UpdatedAt, ClaimNumber, Outstanding }

public enum SortDirection { Asc, Desc }

/// <summary>Query string of <c>GET /claims</c>. Repeat a key for several values: <c>?status=InReview&amp;status=Approved</c>.</summary>
public sealed class ClaimListQueryDto
{
    public CaseloadView View { get; set; } = CaseloadView.MyActions;
#pragma warning disable CA1819 // arrays bind cleanly from repeated query keys
    public ClaimStatus[]? Status { get; set; }
    public ClaimPriority[]? Priority { get; set; }
#pragma warning restore CA1819
    public LineOfBusiness? LineOfBusiness { get; set; }
    public SlaState? Sla { get; set; }
    /// <summary>Free text: claim number, external reference, policy number or policyholder name.</summary>
    public string? Q { get; set; }
    public CaseloadSortField SortBy { get; set; } = CaseloadSortField.SlaDueAt;
    public SortDirection SortDirection { get; set; } = SortDirection.Asc;
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public sealed record ClaimListItemDto(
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
    SlaState? SlaState,
    MoneyDto Outstanding,
    bool HasPendingReserve,
    string AssignedAdjusterName,
    DateTimeOffset UpdatedAt);

public sealed record CaseloadCountsDto(int MyActions, int WaitingOnOthers, int All);

public sealed record CaseloadPageDto(
    IReadOnlyList<ClaimListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    CaseloadCountsDto Counts);
