using Claims.Models.Enums;

namespace Claims.Api.Application.Interfaces;

/// <summary>
/// Who is acting and under which correlation id. In the API this comes from the verified JWT; in the worker and
/// the seeder it is the system.
/// </summary>
public interface IRequestContext
{
    Guid? UserId { get; }
    UserRole? Role { get; }
    string? MarketCode { get; }
    string? DisplayName { get; }
    string CorrelationId { get; }
    bool IsSystem { get; }
}
