using Claims.Api.Domain.Rules;

namespace Claims.UnitTests.Domain;

public class DeliveryPolicyTests
{
    private static readonly TimeSpan Base = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 30)]
    [InlineData(3, 120)]
    [InlineData(4, 600)]
    [InlineData(9, 600)] // beyond the schedule: stays at the last step
    public void Backs_off_exponentially_from_the_base_delay(int failedAttempt, int expectedSeconds) =>
        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), DeliveryPolicy.DelayAfter(failedAttempt, Base, random: 0.5));

    [Fact]
    public void Jitter_stays_within_twenty_percent()
    {
        Assert.Equal(TimeSpan.FromSeconds(24), DeliveryPolicy.DelayAfter(2, Base, random: 0));
        Assert.Equal(TimeSpan.FromSeconds(36), DeliveryPolicy.DelayAfter(2, Base, random: 1));
    }

    [Fact]
    public void Five_attempts_then_stop()
    {
        Assert.True(DeliveryPolicy.CanRetry(4));
        Assert.False(DeliveryPolicy.CanRetry(5));
    }
}
