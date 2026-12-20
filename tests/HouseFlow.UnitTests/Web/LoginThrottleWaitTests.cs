using FluentAssertions;
using HouseFlow.Web.Features.Auth;

namespace HouseFlow.UnitTests.Web;

/// <summary>The wait shown on the login page after a 429 (#539): Retry-After rounded up to the minute.</summary>
public class LoginThrottleWaitTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(59, 1)]
    [InlineData(60, 1)]
    [InlineData(61, 2)]
    [InlineData(150, 3)]
    [InlineData(180, 3)]
    [InlineData(900, 15)]
    public void Minutes_RoundsTheRetryAfterUpToTheWholeMinute(int seconds, int expected) =>
        LoginThrottleWait.Minutes(TimeSpan.FromSeconds(seconds)).Should().Be(expected);

    [Fact]
    public void Minutes_WithoutDelay_IsNull()
    {
        LoginThrottleWait.Minutes(null).Should().BeNull();
        LoginThrottleWait.Minutes(TimeSpan.Zero).Should().BeNull();
    }
}
