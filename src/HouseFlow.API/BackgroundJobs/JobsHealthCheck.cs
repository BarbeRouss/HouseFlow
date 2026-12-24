using Hangfire;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace HouseFlow.API.BackgroundJobs;

/// <summary>
/// Freshness of the nightly GDPR purge, evaluated by <c>/health/jobs</c> only (never by <c>/alive</c>: a
/// background-job problem must not restart the API, #595). Healthy while the last fully successful pass of
/// <c>data-retention</c>, read from the Hangfire storage, is younger than <see cref="JobWatch.MaxAge"/>.
/// Unhealthy when it is older, missing, unreadable, or when the storage cannot be reached. No in-memory state.
/// </summary>
public sealed class JobsHealthCheck(JobStorage storage, TimeProvider timeProvider, ILogger<JobsHealthCheck> logger) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var connection = storage.GetConnection();
            var entries = connection.GetAllEntriesFromHash(JobWatch.HashKey);

            if (entries is null || !entries.TryGetValue(JobWatch.DataRetentionJobId, out var value) || !JobWatch.TryParse(value, out var lastSuccess))
                return Task.FromResult(HealthCheckResult.Unhealthy("No readable date of the last successful data-retention pass"));

            var age = timeProvider.GetUtcNow() - lastSuccess;
            return Task.FromResult(age < JobWatch.MaxAge
                ? HealthCheckResult.Healthy($"Last successful data-retention pass {age.TotalHours:F1} h ago")
                : HealthCheckResult.Unhealthy($"Last successful data-retention pass {age.TotalHours:F1} h ago"));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Jobs health check could not read the Hangfire storage");
            return Task.FromResult(HealthCheckResult.Unhealthy($"Hangfire storage unreachable ({ex.GetType().Name})"));
        }
    }
}
