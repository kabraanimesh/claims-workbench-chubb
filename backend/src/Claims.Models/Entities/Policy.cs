using Claims.Models.Common;
using Claims.Models.Enums;
using Claims.Models.Values;

namespace Claims.Models.Entities;

public class Policy : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string PolicyNumber { get; set; }
    public Guid PolicyholderId { get; set; }
    public Policyholder? Policyholder { get; set; }
    public LineOfBusiness LineOfBusiness { get; set; }
    public required string MarketCode { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly EffectiveTo { get; set; }
    public decimal SumInsured { get; set; }
    public decimal Excess { get; set; }
    public required string Currency { get; set; }
    public PolicyStatus Status { get; set; }
    /// <summary>Product-specific coverages (JSONB).</summary>
    public List<Coverage> Coverages { get; set; } = [];
}
