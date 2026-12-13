namespace Claims.Models.Values;

// Value objects stored as JSONB columns (shape varies by product/market, read as a whole).

public sealed class Address
{
    public string? Line1 { get; set; }
    public string? Line2 { get; set; }
    public string? City { get; set; }
    public string? Region { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }
}

public sealed class ContactDetails
{
    public string? Email { get; set; }
    public string? Phone { get; set; }
}

public sealed class Coverage
{
    public required string Name { get; set; }
    public decimal Limit { get; set; }
    public decimal Excess { get; set; }
}

public sealed class VehicleDetails
{
    public string? Vin { get; set; }
    public string? RegistrationPlate { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public int? Mileage { get; set; }
}

public sealed class PropertyDetails
{
    public Address? Address { get; set; }
    public string? ConstructionType { get; set; }
    public int? YearBuilt { get; set; }
    public int? Bedrooms { get; set; }
}
