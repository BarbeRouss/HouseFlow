using FluentAssertions;
using Hangfire;
using Hangfire.Storage;
using Hangfire.Storage.Monitoring;
using HouseFlow.API.BackgroundJobs;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;

namespace HouseFlow.UnitTests.BackgroundJobs;

public class HangfireHealthCheckTests
{
    private const string Machine = "ca-houseflow-api--abc";

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static readonly DateTimeOffset Start = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);

    private readonly ManualTimeProvider _time = new(Start);
    private readonly Mock<IMonitoringApi> _api = new();
    private readonly Mock<JobStorage> _storage = new();

    private HangfireHealthCheck Create()
    {
        _storage.Setup(s => s.GetMonitoringApi()).Returns(_api.Object);
        return new HangfireHealthCheck(_storage.Object, _time, NullLogger<HangfireHealthCheck>.Instance, Machine);
    }

    private void ServerWith(string name, DateTimeOffset heartbeat) =>
        _api.Setup(a => a.Servers()).Returns([new ServerDto { Name = name, Heartbeat = heartbeat.UtcDateTime }]);

    private static Task<HealthCheckResult> Check(HangfireHealthCheck check) => check.CheckHealthAsync(new HealthCheckContext());

    [Fact]
    public async Task Fresh_heartbeat_is_healthy()
    {
        ServerWith($"{Machine}:12:guid", Start.AddSeconds(-30));

        (await Check(Create())).Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Machine_name_match_ignores_case()
    {
        ServerWith($"{Machine.ToUpperInvariant()}:12:guid", Start);
        var check = Create();
        _time.Advance(TimeSpan.FromMinutes(11));
        ServerWith($"{Machine.ToUpperInvariant()}:12:guid", Start.AddMinutes(11));

        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);
        (await Check(check)).Description.Should().Contain("fresh");
    }

    [Fact]
    public async Task Stale_heartbeat_is_healthy_within_tolerance_then_unhealthy()
    {
        ServerWith($"{Machine}:12:guid", Start.AddMinutes(-20));
        var check = Create();

        _time.Advance(TimeSpan.FromMinutes(9));
        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);

        _time.Advance(TimeSpan.FromMinutes(2));
        (await Check(check)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Storage_exception_is_healthy_within_tolerance_then_unhealthy_and_never_throws()
    {
        _api.Setup(a => a.Servers()).Throws(new InvalidOperationException("db down"));
        var check = Create();

        _time.Advance(TimeSpan.FromMinutes(9));
        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);

        _time.Advance(TimeSpan.FromMinutes(2));
        (await Check(check)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public async Task Success_resets_the_tolerance_window()
    {
        ServerWith($"{Machine}:12:guid", Start.AddMinutes(-20));
        var check = Create();
        _time.Advance(TimeSpan.FromMinutes(8));
        ServerWith($"{Machine}:12:guid", Start.AddMinutes(8));
        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);

        _api.Setup(a => a.Servers()).Throws(new InvalidOperationException("db down"));
        _time.Advance(TimeSpan.FromMinutes(9));

        (await Check(check)).Status.Should().Be(HealthStatus.Healthy);
    }

    [Fact]
    public async Task Server_of_another_machine_is_ignored()
    {
        ServerWith("other-machine:12:guid", Start);
        var check = Create();
        _time.Advance(TimeSpan.FromMinutes(11));
        ServerWith("other-machine:12:guid", Start.AddMinutes(11));

        (await Check(check)).Status.Should().Be(HealthStatus.Unhealthy);
    }

    [Fact]
    public void Connection_factory_returns_a_connection_from_the_shared_data_source_without_password()
    {
        using var dataSource = new NpgsqlDataSourceBuilder("Host=localhost;Database=houseflow;Username=app").Build();

        using var connection = new DataSourceConnectionFactory(dataSource).GetOrCreateConnection();

        connection.Should().NotBeNull();
        connection.ConnectionString.Should().NotContainEquivalentOf("Password");
        connection.ConnectionString.Should().Contain("Database=houseflow");
    }
}
