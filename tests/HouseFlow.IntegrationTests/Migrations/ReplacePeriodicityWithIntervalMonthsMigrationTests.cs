using FluentAssertions;
using HouseFlow.Application.Common;
using HouseFlow.Core.Entities;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace HouseFlow.IntegrationTests.Migrations;

/// <summary>
/// The <c>ReplacePeriodicityWithIntervalMonths</c> migration (#477) folds <c>Periodicity</c>, <c>CustomMonths</c> and
/// <c>CustomDays</c> into one <c>IntervalMonths</c> column. A database at the previous level, with one row of every case,
/// is migrated: each row gets the expected interval, the useless anchors are dropped, the history is kept, and the number
/// of rows converted from <c>CustomDays</c> is raised as a PostgreSQL warning.
/// </summary>
[Collection("Integration")]
public class ReplacePeriodicityWithIntervalMonthsMigrationTests
{
    private const string PreviousMigration = "20261218081912_RenameMaintenanceVocabulary";
    private const string Migration = "20261218161612_ReplacePeriodicityWithIntervalMonths";
    private const string DatabaseName = "houseflow_interval_months_test";

    // Former Periodicity values (the enum no longer exists): 0 Annual, 1 Semestrial, 2 Quarterly, 3 Monthly, 4 Custom, 5 Biennial, 6 None.
    private sealed record Row(
        string Name, int Periodicity, int? CustomDays, int? CustomMonths, int ScheduleMode, int? AnchorDay, int? AnchorMonth, int? AnchorYear,
        int? ExpectedInterval, int? ExpectedAnchorMonth = null, int? ExpectedAnchorYear = null);

    private static readonly Row[] Rows =
    [
        new("monthly", 3, null, null, 0, null, null, null, 1),
        new("quarterly", 2, null, null, 0, null, null, null, 3),
        new("semestrial", 1, null, null, 0, null, null, null, 6),
        new("annual", 0, null, null, 0, null, null, null, 12),
        new("biennial", 5, null, null, 0, null, null, null, 24),
        new("none", 6, null, null, 0, null, null, null, null),
        new("custom-18-months", 4, null, 18, 0, null, null, null, 18),
        new("custom-10-days", 4, 10, null, 0, null, null, null, 1),
        new("custom-45-days", 4, 45, null, 0, null, null, null, 1),
        new("custom-365-days", 4, 365, null, 0, null, null, null, 12),
        new("custom-3650-days", 4, 3650, null, 0, null, null, null, 120),
        // « À date fixe »: the anchor stays as stored, but the year a divisor of 12 does not need and the month of a monthly grid go.
        new("fixed-annual", 0, null, null, 1, 1, 10, null, 12, 10, null),
        new("fixed-monthly", 3, null, null, 1, 15, null, null, 1, null, null),
        new("fixed-biennial", 5, null, null, 1, 1, 10, 2027, 24, 10, 2027),
        new("fixed-custom-12", 4, null, 12, 1, 1, 10, 2026, 12, 10, null),
        new("fixed-custom-3", 4, null, 3, 1, 1, 11, 2026, 3, 11, null),
        new("fixed-custom-1", 4, null, 1, 1, 5, 3, 2026, 1, null, null),
        new("fixed-custom-18", 4, null, 18, 1, 15, 1, 2026, 18, 1, 2026),
    ];

    private readonly IntegrationTestFixture _fixture;

    public ReplacePeriodicityWithIntervalMonthsMigrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrate_FromThePreviousLevel_ConvertsEveryCase_KeepsTheHistory_AndLogsTheCustomDaysCount()
    {
        var server = new NpgsqlConnectionStringBuilder(await _fixture.GetDatabaseConnectionStringAsync());
        var admin = new NpgsqlConnectionStringBuilder(server.ConnectionString) { Database = "postgres", Pooling = false };
        await using (var adminConnection = new NpgsqlConnection(admin.ConnectionString))
        {
            await adminConnection.OpenAsync();
            await using var reset = new NpgsqlCommand(
                $"DROP DATABASE IF EXISTS {DatabaseName} WITH (FORCE); CREATE DATABASE {DatabaseName};", adminConnection);
            await reset.ExecuteNonQueryAsync();
        }

        var target = new NpgsqlConnectionStringBuilder(server.ConnectionString) { Database = DatabaseName, Pooling = false };
        var userId = Guid.NewGuid();
        var houseId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var ids = Rows.ToDictionary(r => r.Name, _ => Guid.NewGuid());
        var interventionId = Guid.NewGuid();
        var notices = new List<string>();

        try
        {
            // The migrator runs on this connection, so that the notices of the database reach the test.
            await using (var migrationConnection = new NpgsqlConnection(target.ConnectionString))
            {
                migrationConnection.Notice += (_, e) => notices.Add(e.Notice.MessageText);
                var options = new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(migrationConnection).Options;
                await using var context = new HouseFlowDbContext(options);
                await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

                await using var connection = new NpgsqlConnection(target.ConnectionString);
                await connection.OpenAsync();
                await ExecuteAsync(connection, $"""
                    INSERT INTO "Users" ("Id", "Email", "FirstName", "LastName", "PasswordHash", "CreatedAt")
                    VALUES ('{userId}', 'interval.{userId:N}@example.com', 'Interval', 'Test', 'x', now());
                    INSERT INTO "Houses" ("Id", "Name", "ColorKey", "UserId", "CreatedAt")
                    VALUES ('{houseId}', 'Maison', 'blue', '{userId}', now());
                    INSERT INTO "Devices" ("Id", "Name", "Type", "HouseId", "CreatedAt")
                    VALUES ('{deviceId}', 'Chaudière', 'Heating', '{houseId}', now());
                    """);
                foreach (var row in Rows)
                {
                    await ExecuteAsync(connection, $"""
                        INSERT INTO "Maintenances"
                            ("Id", "Name", "Periodicity", "CustomDays", "CustomMonths", "ScheduleMode", "AnchorDay", "AnchorMonth", "AnchorYear", "DeviceId", "CreatedAt")
                        VALUES ('{ids[row.Name]}', '{row.Name}', {row.Periodicity}, {Sql(row.CustomDays)}, {Sql(row.CustomMonths)}, {row.ScheduleMode},
                                {Sql(row.AnchorDay)}, {Sql(row.AnchorMonth)}, {Sql(row.AnchorYear)}, '{deviceId}', now());
                        """);
                }
                await ExecuteAsync(connection, $"""
                    INSERT INTO "Interventions" ("Id", "Date", "Cost", "Provider", "Notes", "MaintenanceId", "CreatedAt")
                    VALUES ('{interventionId}', '2026-05-01T00:00:00Z', 120.50, 'Plombier', 'RAS', '{ids["annual"]}', now());
                    """);

                await context.GetService<IMigrator>().MigrateAsync(Migration);
            }

            await using var verify = new HouseFlowDbContext(new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(target.ConnectionString).Options);
            // Projected: the model has moved on (date columns), the database is at the interval-months level.
            var stored = await verify.Maintenances.AsNoTracking()
                .Select(m => new { m.Id, m.Name, m.IntervalMonths, m.ScheduleMode, m.AnchorDay, m.AnchorMonth, m.AnchorYear })
                .ToDictionaryAsync(m => m.Name);

            stored.Should().HaveCount(Rows.Length);
            foreach (var row in Rows)
            {
                var type = stored[row.Name];
                type.Id.Should().Be(ids[row.Name], row.Name);
                type.IntervalMonths.Should().Be(row.ExpectedInterval, row.Name);
                type.ScheduleMode.Should().Be((ScheduleMode)row.ScheduleMode, row.Name);
                type.AnchorDay.Should().Be(row.AnchorDay, row.Name);
                type.AnchorMonth.Should().Be(row.ScheduleMode == 1 ? row.ExpectedAnchorMonth : row.AnchorMonth, row.Name);
                type.AnchorYear.Should().Be(row.ScheduleMode == 1 ? row.ExpectedAnchorYear : row.AnchorYear, row.Name);
            }

            // The history is untouched.
            var intervention = await verify.Interventions.AsNoTracking()
                .Select(i => new { i.Id, i.MaintenanceId, i.Cost })
                .SingleAsync();
            intervention.Id.Should().Be(interventionId);
            intervention.MaintenanceId.Should().Be(ids["annual"]);
            intervention.Cost.Should().Be(120.50m);

            // Dropping the year of a former « Autre » of 12 / 3 months moves no due date: same grid before and after.
            foreach (var (name, was) in new[]
            {
                ("fixed-custom-12", new MaintenanceSchedule(12, ScheduleMode.FixedDate, 1, 10, 2026)),
                ("fixed-custom-3", new MaintenanceSchedule(3, ScheduleMode.FixedDate, 1, 11, 2026)),
            })
            {
                var now = stored[name];
                var after = new MaintenanceSchedule(now.IntervalMonths, now.ScheduleMode, now.AnchorDay, now.AnchorMonth, now.AnchorYear);
                foreach (var done in new[] { Date(2026, 3, 15), Date(2027, 9, 20), Date(2029, 12, 31) })
                    after.NextDue(done).Should().Be(was.NextDue(done), $"{name} done {done:yyyy-MM-dd}");
            }

            // The old columns are gone, the new one is there.
            await using var check = new NpgsqlConnection(target.ConnectionString);
            await check.OpenAsync();
            (await ScalarAsync(check, """
                SELECT count(*) FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = 'Maintenances' AND column_name IN ('Periodicity', 'CustomMonths', 'CustomDays')
                """)).Should().Be(0L);
            (await ScalarAsync(check, """
                SELECT count(*) FROM information_schema.columns
                WHERE table_schema = 'public' AND table_name = 'Maintenances' AND column_name = 'IntervalMonths'
                """)).Should().Be(1L);

            // Only the number of CustomDays rows (4 here: 10, 45, 365, 3650), no data.
            notices.Should().Contain(n => n.Contains("IntervalMonths migration: 4 CustomDays rows converted"));
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await using var adminConnection = new NpgsqlConnection(admin.ConnectionString);
            await adminConnection.OpenAsync();
            await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {DatabaseName} WITH (FORCE);", adminConnection);
            await drop.ExecuteNonQueryAsync();
        }
    }

    private static DateOnly Date(int y, int m, int d) => new(y, m, d);

    private static string Sql(int? value) => value is { } v ? v.ToString() : "NULL";

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return await command.ExecuteScalarAsync();
    }
}
