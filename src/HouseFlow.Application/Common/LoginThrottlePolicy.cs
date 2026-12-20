namespace HouseFlow.Application.Common;

/// <summary>
/// Rule of the per-account login throttle (issue #539): the 5th consecutive failure locks the
/// account for 1 minute, each further failure once the lock is over doubles the delay (2, 4, 8
/// minutes) up to 15 minutes. A success, or 24 hours without failure, resets the counter.
/// </summary>
public static class LoginThrottlePolicy
{
    /// <summary>The failure that triggers the first lock-out (the earlier ones are answered normally).</summary>
    public const int Threshold = 5;

    public const int FirstDelayMinutes = 1;
    public const int MaxDelayMinutes = 15;

    /// <summary>Quiet time after which the failure counter starts again from zero.</summary>
    public static readonly TimeSpan ResetAfter = TimeSpan.FromHours(24);

    /// <summary>Lock-out triggered by the <paramref name="failureCount"/>-th consecutive failure (zero below the threshold).</summary>
    public static TimeSpan DelayFor(int failureCount)
    {
        if (failureCount < Threshold) return TimeSpan.Zero;
        var exponent = Math.Min(failureCount - Threshold, 10);
        return TimeSpan.FromMinutes(Math.Min(FirstDelayMinutes * Math.Pow(2, exponent), MaxDelayMinutes));
    }
}
