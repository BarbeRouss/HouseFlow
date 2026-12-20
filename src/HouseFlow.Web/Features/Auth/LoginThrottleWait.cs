namespace HouseFlow.Web.Features.Auth;

/// <summary>
/// Wait shown on the login page after a 429 (<c>login_throttled</c> per account, or <c>rate_limited</c>
/// per IP): the server's <c>Retry-After</c> rounded up to the whole minute, never below one. The
/// client keeps no clock: the delay is whatever the last response said.
/// </summary>
public static class LoginThrottleWait
{
    /// <summary>Minutes to wait, or null when the response carried no delay (the message then names none).</summary>
    public static int? Minutes(TimeSpan? retryAfter) =>
        retryAfter is { } wait && wait > TimeSpan.Zero ? Math.Max(1, (int)Math.Ceiling(wait.TotalMinutes)) : null;
}
