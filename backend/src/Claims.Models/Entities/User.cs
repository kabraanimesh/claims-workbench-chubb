using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

public class User : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Username { get; set; }
    public required string DisplayName { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public UserRole Role { get; set; }
    public required string MarketCode { get; set; }
    public Market? Market { get; set; }
    /// <summary>Maximum total incurred (in market currency) this user may reserve without approval.</summary>
    public decimal ReserveAuthorityLimit { get; set; }
    public Guid? SupervisorId { get; set; }
    public User? Supervisor { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}
