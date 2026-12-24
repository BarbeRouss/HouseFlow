using FluentAssertions;
using Hangfire;
using Hangfire.Storage;
using HouseFlow.API.BackgroundJobs;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace HouseFlow.UnitTests.BackgroundJobs;

public class JobsHealthCheckTests
{
    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static readonly DateTimeOffset Start = new(2026, 12, 24, 3, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(Start);
    private readonly Mock<IStorageConnection> _connection = new();
    private readonly Mock<JobStorage> _storage = new();

    private JobsHealthCheck Create()
    {
        _storage.Setup(s => s.GetConnection()).Returns(_connection.Object);
        return new JobsHealthCheck(_storage.Object, _time, NullLogger<JobsHealthCheck>.Instance);
    }

    private void Hash(params (string Id, string Value)[] entries) =>
        _connection.Setup(c => c.GetAllEntriesFromHash(JobWatch.HashKey))
            .Returns(entries.ToDictionary(e => e.Id, e => e.Value));

    private static Task<HealthCheckResult> Check(JobsHealthCheck check) => check.CheckHealthAsync(new HealthCheckContext());

    [Fact]
    public async Task Success_less_than_36_hours_ago_is_healthy()
    {
        Hash((JobWatch.DataRetentionJobId, JobWatch.Format(Start.AddHours(-35))));

        (await Check(Create())).Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Success_more_than_36_hours_ago_is_unhealthy()
    {
        Hash((JobWatch.DataRetentionJobId, JobWatch.Format(Start.AddHours(-37))));

        (await Check(Create())).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Healthy_date_ages_into_unhealthy_when_no_pass_succeeds()
    {
        // A failed pass writes nothing (see RecurringJobSuccessFilterTests): the date only ages.
        Hash((JobWatch.DataRetentionJobId, JobWatch.Format(Start.AddHours(-20))));
        var check = Create();
        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);

        _time.Advance(TimeSpan.FromHours(17));

        (await Check(check)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Never_run_storage_is_healthy_before_36_hours_and_unhealthy_after()
    {
        // The start marker written at startup is the only date until the first success.
        var stored = new Dictionary<string, string>();
        _connection.Setup(c => c.GetAllEntriesFromHash(JobWatch.HashKey)).Returns(() => stored);
        _connection.Setup(c => c.SetRangeInHash(JobWatch.HashKey, It.IsAny<IEnumerable<KeyValuePair<string, string>>>()))
            .Callback<string, IEnumerable<KeyValuePair<string, string>>>((_, pairs) =>
            {
                foreach (var (key, value) in pairs) stored[key] = value;
            });
        JobWatch.EnsureStart(_connection.Object, JobWatch.DataRetentionJobId, Start);
        var check = Create();

        _time.Advance(TimeSpan.FromHours(35));
        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);

        _time.Advance(TimeSpan.FromHours(2));
        (await Check(check)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public void EnsureStart_keeps_an_existing_date()
    {
        Hash((JobWatch.DataRetentionJobId, JobWatch.Format(Start.AddHours(-5))));

        JobWatch.EnsureStart(_connection.Object, JobWatch.DataRetentionJobId, Start);

        _connection.Verify(c => c.SetRangeInHash(It.IsAny<string>(), It.IsAny<IEnumerable<KeyValuePair<string, string>>>()), Times.Never);
    }

    [Fact]
    public async Task Missing_entry_is_unhealthy()
    {
        Hash(("another-job", JobWatch.Format(Start)));

        (await Check(Create())).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Unreadable_date_is_unhealthy()
    {
        Hash((JobWatch.DataRetentionJobId, "not a date"));

        (await Check(Create())).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Storage_exception_is_unhealthy_and_never_throws()
    {
        _connection.Setup(c => c.GetAllEntriesFromHash(JobWatch.HashKey)).Throws(new InvalidOperationException("db down"));

        var result = await Check(Create());

        result.Status.Should().Be(HealthStatus.Unhealthy);
        result.Description.Should().NotContain("db down");
    }
}
