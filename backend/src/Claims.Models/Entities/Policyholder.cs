using Claims.Models.Common;
using Claims.Models.Enums;
using Claims.Models.Values;

namespace Claims.Models.Entities;

public class Policyholder : IEntity
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public PolicyholderKind Kind { get; set; }
    public required string FullName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public Address Address { get; set; } = new();
    public List<Policy> Policies { get; set; } = [];
}
