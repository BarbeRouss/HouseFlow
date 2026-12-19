using Hangfire;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HouseFlow.API.BackgroundJobs;

/// <summary>
/// Liveness of the Hangfire server of this instance, evaluated by <c>/alive</c> (Container Apps liveness
/// probe) and <c>/health</c>. Healthy while a server of this machine has a heartbeat younger than
/// <see cref="HeartbeatMaxAge"/>. A failing check (no fresh heartbeat, or storage unreachable) only turns
/// Unhealthy once <see cref="FailureTolerance"/> has elapsed since the last success, so a short PostgreSQL
/// outage does not restart the API. Must be a singleton: it carries the time of the last success.
/// </summary>
public sealed class HangfireHealthCheck : IHealthCheck
{
    public static readonly TimeSpan HeartbeatMaxAge = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan FailureTolerance = TimeSpan.FromMinutes(10);

    private readonly JobStorage _storage;
    private readonly TimeProvider _timeProvider;
    private readonly string _machineName;
    private readonly ILogger<HangfireHealthCheck> _logger;
    private readonly object _lock = new();
    private DateTimeOffset _lastSuccess;

    public HangfireHealthCheck(JobStorage storage, TimeProvider timeProvider, ILogger<HangfireHealthCheck> logger,
        string? machineName = null)
    {
        _storage = storage;
        _timeProvider = timeProvider;
        _logger = logger;
        _machineName = machineName ?? Environment.MachineName;
        // Grace period at startup: the startup probe on /alive runs before the first heartbeat.
        _lastSuccess = timeProvider.GetUtcNow();
    }

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var now = _timeProvider.GetUtcNow();
        string? failure = null;

        try
        {
            var prefix = _machineName + ":";
            var fresh = _storage.GetMonitoringApi().Servers().Any(s =>
                s.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && s.Heartbeat is { } heartbeat
                && now - new DateTimeOffset(DateTime.SpecifyKind(heartbeat, DateTimeKind.Utc)) < HeartbeatMaxAge);

            if (fresh)
            {
                lock (_lock) _lastSuccess = now;
                return Task.FromResult(HealthCheckResult.Healthy("Hangfire server heartbeat is fresh"));
            }

            failure = "no recent heartbeat from this instance's Hangfire server";
        }
        catch (Exception ex)
        {
            failure = $"Hangfire storage unreachable ({ex.GetType().Name})";
            _logger.LogWarning(ex, "Hangfire health check could not read the server heartbeat");
        }

        DateTimeOffset lastSuccess;
        lock (_lock) lastSuccess = _lastSuccess;

        return Task.FromResult(now - lastSuccess < FailureTolerance
            ? HealthCheckResult.Healthy($"Hangfire degraded since {lastSuccess:O}: {failure}")
            : HealthCheckResult.Unhealthy($"Hangfire failing since {lastSuccess:O}: {failure}"));
    }
}
