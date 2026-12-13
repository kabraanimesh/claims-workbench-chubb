using Claims.Api.Domain.Rules;
using Claims.Models.Enums;

namespace Claims.UnitTests.Domain;

public class SlaPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ClaimPriority.Urgent, 2)]
    [InlineData(ClaimPriority.High, 5)]
    [InlineData(ClaimPriority.Normal, 10)]
    [InlineData(ClaimPriority.Low, 20)]
    public void Due_date_depends_on_priority(ClaimPriority priority, int days)
    {
        Assert.Equal(Now.AddDays(days), SlaPolicy.DueAt(priority, Now));
    }

    [Theory]
    [InlineData(72, SlaState.OnTrack)]
    [InlineData(48, SlaState.DueSoon)]
    [InlineData(1, SlaState.DueSoon)]
    [InlineData(-1, SlaState.Breached)]
    public void State_reflects_time_to_due(int hoursUntilDue, SlaState expected)
    {
        Assert.Equal(expected, SlaPolicy.StateAt(Now.AddHours(hoursUntilDue), Now));
    }
}
