namespace Claims.Api.Application.Dtos.Common;

/// <summary>Money on the wire: amount as a decimal string ("1234.50") so no client ever sees float rounding.</summary>
public sealed record MoneyDto(string Amount, string Currency);

public sealed record AddressDto(string? Line1, string? Line2, string? City, string? Region, string? PostalCode, string? CountryCode);

public sealed record UserSummaryDto(Guid Id, string DisplayName);
