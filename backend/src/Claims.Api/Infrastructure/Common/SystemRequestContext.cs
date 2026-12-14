using Claims.Api.Application.Interfaces;
using Claims.Models.Enums;

namespace Claims.Api.Infrastructure.Common;

/// <summary>Request context for non-HTTP hosts (worker, seeder). The API registers its own JWT-based context.</summary>
public sealed class SystemRequestContext : IRequestContext
{
    public Guid? UserId => null;
    public UserRole? Role => null;
    public string? MarketCode => null;
    public string? DisplayName => "System";
    public string CorrelationId { get; } = Guid.NewGuid().ToString("N");
    public bool IsSystem => true;
}
