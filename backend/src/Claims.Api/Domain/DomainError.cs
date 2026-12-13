namespace Claims.Api.Domain;

/// <summary>A business-rule violation. Application maps these to Result errors (→ 400/409 ProblemDetails).</summary>
public sealed record DomainError(string Code, string Message);
