using Claims.Api.Domain;

namespace Claims.Api.Application.Common;

/// <summary>How an error should surface over HTTP. Mapped to status codes in Claims.Api only.</summary>
public enum ErrorType
{
    Validation,          // 400
    Unauthorized,        // 401
    Forbidden,           // 403
    NotFound,            // 404
    Conflict,            // 409 — business rule / state conflict
    PreconditionFailed,  // 412 — stale If-Match (ETag)
    PreconditionRequired // 428 — missing If-Match
}

public sealed record Error(string Code, string Message, ErrorType Type, IReadOnlyDictionary<string, string[]>? Fields = null)
{
    public static Error Validation(string code, string message, IReadOnlyDictionary<string, string[]>? fields = null) =>
        new(code, message, ErrorType.Validation, fields);

    public static Error NotFound(string entity, object id) =>
        new($"{entity.ToLowerInvariant()}.not_found", $"{entity} '{id}' was not found.", ErrorType.NotFound);

    public static Error Forbidden(string message) => new("forbidden", message, ErrorType.Forbidden);

    public static Error Unauthorized(string message) => new("unauthorized", message, ErrorType.Unauthorized);

    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);

    public static Error StaleVersion() =>
        new("concurrency.stale", "This claim was changed by someone else. Reload to see the latest version.", ErrorType.PreconditionFailed);

    public static Error VersionRequired() =>
        new("concurrency.if_match_required", "An If-Match header with the claim's ETag is required.", ErrorType.PreconditionRequired);

    /// <summary>Business-rule violations from the domain surface as conflicts unless they are input problems.</summary>
    public static Error FromDomain(DomainError error, ErrorType type = ErrorType.Conflict)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(error.Code, error.Message, type);
    }
}
