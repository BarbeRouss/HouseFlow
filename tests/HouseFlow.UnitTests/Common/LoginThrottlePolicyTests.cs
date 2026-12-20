using FluentAssertions;
using HouseFlow.Application.Common;

namespace HouseFlow.UnitTests.Common;

public class LoginThrottlePolicyTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(7, 4)]
    [InlineData(8, 8)]
    [InlineData(9, 15)]
    [InlineData(10, 15)]
    [InlineData(500, 15)]
    public void DelayFor_DoublesFromTheThresholdAndIsCappedAt15Minutes(int failureCount, int expectedMinutes) =>
        LoginThrottlePolicy.DelayFor(failureCount).Should().Be(TimeSpan.FromMinutes(expectedMinutes));
}
