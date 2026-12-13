using Claims.Models.Common;
using Claims.Models.Enums;
using Claims.Models.Values;

namespace Claims.Models.Entities;

public class ClaimParty : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid ClaimId { get; set; }
    public PartyRole Role { get; set; }
    public required string Name { get; set; }
    public ContactDetails Contact { get; set; } = new();
}
