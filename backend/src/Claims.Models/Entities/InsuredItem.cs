using Claims.Models.Common;
using Claims.Models.Enums;
using Claims.Models.Values;

namespace Claims.Models.Entities;

/// <summary>The vehicle or property the claim concerns. Exactly one of Vehicle/Property is set.</summary>
public class InsuredItem : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public InsuredItemType ItemType { get; set; }
    public required string Description { get; set; }
    public VehicleDetails? Vehicle { get; set; }
    public PropertyDetails? Property { get; set; }
}
