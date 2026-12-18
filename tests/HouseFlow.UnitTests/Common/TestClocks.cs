using HouseFlow.Application.Interfaces;

namespace HouseFlow.UnitTests.Common;

/// <summary>An instant fixed by the test: the « server clock » (<see cref="TimeProvider"/>) of the API.</summary>
internal sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

/// <summary>The caller's calendar day fixed by the test: what the browser sends as <c>today</c>.</summary>
internal sealed class FixedBusinessDate(DateOnly today) : IBusinessDate
{
    public DateOnly Today { get; set; } = today;
}
