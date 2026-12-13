using System.Globalization;
using Claims.Api.Application.Dtos.Common;
using Claims.Models.Values;

namespace Claims.Api.Application.Mapping;

internal static class CommonMapping
{
    public static MoneyDto Money(decimal amount, string currency) =>
        new(amount.ToString("0.00", CultureInfo.InvariantCulture), currency);

    public static AddressDto ToDto(this Address address) =>
        new(address.Line1, address.Line2, address.City, address.Region, address.PostalCode, address.CountryCode);
}
