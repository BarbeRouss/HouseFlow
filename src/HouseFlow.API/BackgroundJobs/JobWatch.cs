using System.Globalization;
using Hangfire.Storage;

namespace HouseFlow.API.BackgroundJobs;

/// <summary>
/// Date of the last successful pass of each recurring job, kept in the Hangfire storage (hash
/// <see cref="HashKey"/>, one field per recurring job id) so that a restart or a deployment neither
/// loses it nor invents one. Hangfire itself only knows the last trigger and the state of the last
/// job, not the last success (#595).
/// </summary>
public static class JobWatch
{
    public const string HashKey = "houseflow:job-watch";

    /// <summary>Recurring job id of <c>DataRetentionJob</c> (the nightly GDPR purge).</summary>
    public const string DataRetentionJobId = "data-retention";

    /// <summary>A successful pass older than this turns <c>/health/jobs</c> Unhealthy.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(36);

    public static string Format(DateTimeOffset instant) => instant.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

    public static bool TryParse(string? value, out DateTimeOffset instant) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out instant);

    /// <summary>
    /// Starting point of the watch: written once, when the job has no date yet (fresh storage, or first
    /// deployment of this check while the job already existed). The first real success overwrites it.
    /// </summary>
    public static void EnsureStart(IStorageConnection connection, string recurringJobId, DateTimeOffset now)
    {
        var entries = connection.GetAllEntriesFromHash(HashKey);
        if (entries is not null && entries.ContainsKey(recurringJobId))
            return;

        connection.SetRangeInHash(HashKey, [new KeyValuePair<string, string>(recurringJobId, Format(now))]);
    }
}
