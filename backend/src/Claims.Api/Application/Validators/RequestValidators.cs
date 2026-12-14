using Claims.Api.Application.Common;
using Claims.Api.Application.Dtos.Auth;
using Claims.Api.Application.Dtos.Claims;
using Claims.Api.Application.Dtos.Partners;
using Claims.Api.Application.Dtos.Reserves;

namespace Claims.Api.Application.Validators;

internal static class RequestValidators
{
    public const int MaxPageSize = 100;
    public const int MaxReasonLength = 1000;
    public const int MaxNoteLength = 4000;

    public static Error? Validate(LoginRequestDto request) => new ValidationErrors()
        .Require(!string.IsNullOrWhiteSpace(request.Username), "username", "Username is required.")
        .Require(!string.IsNullOrEmpty(request.Password), "password", "Password is required.")
        .ToError();

    public static Error? Validate(ClaimListQueryDto query) => new ValidationErrors()
        .Require(query.Page >= 1, "page", "Page starts at 1.")
        .Require(query.PageSize is >= 1 and <= MaxPageSize, "pageSize", $"Page size must be between 1 and {MaxPageSize}.")
        .Require(query.Q is null || query.Q.Length <= 100, "q", "Search text is limited to 100 characters.")
        .ToError();

    public static Error? Validate(TransitionRequestDto request) => new ValidationErrors()
        .Require(Enum.IsDefined(request.ToStatus), "toStatus", "Unknown status.")
        .Require(request.Reason is null || request.Reason.Length <= MaxReasonLength, "reason", $"Reason is limited to {MaxReasonLength} characters.")
        .ToError();

    public static Error? Validate(AddNoteRequestDto request) => new ValidationErrors()
        .Require(!string.IsNullOrWhiteSpace(request.Body), "body", "Note text is required.")
        .Require(request.Body is null || request.Body.Length <= MaxNoteLength, "body", $"Notes are limited to {MaxNoteLength} characters.")
        .ToError();

    public const int MaxSubjectLength = 300;
    public const int MaxMessageLength = 10_000;

    public static Error? Validate(SendMessageRequestDto request) => new ValidationErrors()
        .Require(!string.IsNullOrWhiteSpace(request.Subject), "subject", "Subject is required.")
        .Require(request.Subject is null || request.Subject.Trim().Length <= MaxSubjectLength, "subject", $"Subjects are limited to {MaxSubjectLength} characters.")
        .Require(!string.IsNullOrWhiteSpace(request.Body), "body", "Message text is required.")
        .Require(request.Body is null || request.Body.Trim().Length <= MaxMessageLength, "body", $"Messages are limited to {MaxMessageLength} characters.")
        .ToError();

    public const decimal MaxReserve = 100_000_000m;

    public static Error? Validate(ReserveChangeRequestDto request) => new ValidationErrors()
        .Require(Enum.IsDefined(request.Category), "category", "Unknown reserve category.")
        .Require(request.NewAmount >= 0, "newAmount", "A reserve cannot be negative.")
        .Require(request.NewAmount <= MaxReserve, "newAmount", $"A reserve is limited to {MaxReserve:0}.")
        .Require(decimal.Round(request.NewAmount, 2) == request.NewAmount, "newAmount", "Use at most two decimal places.")
        .Require(!string.IsNullOrWhiteSpace(request.Reason), "reason", "Give a reason for the reserve change.")
        .Require(request.Reason is null || request.Reason.Length <= MaxReasonLength, "reason", $"Reason is limited to {MaxReasonLength} characters.")
        .ToError();

    public static Error? Validate(ReserveDecisionRequestDto request, bool noteRequired) => new ValidationErrors()
        .Require(!noteRequired || !string.IsNullOrWhiteSpace(request.Note), "note", "A note explaining the rejection is required.")
        .Require(request.Note is null || request.Note.Length <= MaxReasonLength, "note", $"Notes are limited to {MaxReasonLength} characters.")
        .ToError();
}
