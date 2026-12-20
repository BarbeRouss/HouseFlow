using HouseFlow.Application.Interfaces;

namespace HouseFlow.UnitTests.Services;

/// <summary>Recording stand-in for <see cref="ILoginThrottle"/> (the real one is SQL, covered by the integration tests).</summary>
public sealed class FakeLoginThrottle : ILoginThrottle
{
    public TimeSpan? RetryAfter { get; set; }
    public List<string> Failures { get; } = [];
    public List<string> Resets { get; } = [];

    public Task<TimeSpan?> GetRetryAfterAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(RetryAfter);

    public Task RecordFailureAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        Failures.Add(normalizedEmail);
        return Task.CompletedTask;
    }

    public Task ResetAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        Resets.Add(normalizedEmail);
        return Task.CompletedTask;
    }
}
