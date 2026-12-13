namespace Claims.Models.Entities;

public class Market
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public required string CurrencyCode { get; set; }
    public required string TimeZone { get; set; }
}
