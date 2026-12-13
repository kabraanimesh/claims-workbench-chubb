using Claims.Models.Common;
using Claims.Models.Enums;

namespace Claims.Models.Entities;

public class Repairer : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }
    public RepairerSpecialism Specialism { get; set; }
    public required string MarketCode { get; set; }
    public required string Email { get; set; }
    public string? Phone { get; set; }
    public decimal Rating { get; set; }
    public bool IsActive { get; set; } = true;
}
