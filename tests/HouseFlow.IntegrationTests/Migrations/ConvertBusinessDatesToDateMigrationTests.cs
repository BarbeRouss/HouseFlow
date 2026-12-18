using FluentAssertions;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace HouseFlow.IntegrationTests.Migrations;

/// <summary>
/// The <c>ConvertBusinessDatesToDate</c> migration (#480) turns the three calendar-day columns from
/// <c>timestamp with time zone</c> into <c>date</c>: a value stored at UTC midnight keeps its day, whatever the time zone
/// of the database session, and a value that is not at midnight keeps the UTC day it was displayed on. <c>Down</c> gives
/// the UTC midnight back.
/// </summary>
[Collection("Integration")]
public class ConvertBusinessDatesToDateMigrationTests
{
    private const string PreviousMigration = "20261218161612_ReplacePeriodicityWithIntervalMonths";
    private const string Migration = "20261218173602_ConvertBusinessDatesToDate";
    private const string DatabaseName = "houseflow_business_dates_test";

    private readonly IntegrationTestFixture _fixture;

    public ConvertBusinessDatesToDateMigrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task MigrateUpAndDown_KeepsEveryDay_WhateverTheSessionTimeZone()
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

        // A session time zone far from UTC: an implicit conversion would move the days.
        var target = new NpgsqlConnectionStringBuilder(server.ConnectionString) { Database = DatabaseName, Pooling = false, Timezone = "Pacific/Auckland" };
        var userId = Guid.NewGuid();
        var houseId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var typeId = Guid.NewGuid();
        var midnightRecord = Guid.NewGuid();
        var lateRecord = Guid.NewGuid();

        try
        {
            var options = new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(target.ConnectionString).Options;
            await using (var context = new HouseFlowDbContext(options))
                await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

            await using var connection = new NpgsqlConnection(target.ConnectionString);
            await connection.OpenAsync();
            await ExecuteAsync(connection, $"""
                INSERT INTO "Users" ("Id", "Email", "FirstName", "LastName", "PasswordHash", "CreatedAt")
                VALUES ('{userId}', 'dates.{userId:N}@example.com', 'Dates', 'Test', 'x', now());
                INSERT INTO "Houses" ("Id", "Name", "ColorKey", "UserId", "CreatedAt")
                VALUES ('{houseId}', 'Maison', 'blue', '{userId}', now());
                INSERT INTO "Devices" ("Id", "Name", "Type", "HouseId", "InstallDate", "CreatedAt")
                VALUES ('{deviceId}', 'Chaudière', 'Heating', '{houseId}', '2026-03-29T00:00:00Z', now());
                INSERT INTO "Maintenances" ("Id", "Name", "IntervalMonths", "ScheduleMode", "BaselineDueDate", "DeviceId", "CreatedAt")
                VALUES ('{typeId}', 'Entretien', 12, 0, '2026-10-25T00:00:00Z', '{deviceId}', now());
                INSERT INTO "Interventions" ("Id", "Date", "MaintenanceId", "CreatedAt")
                VALUES ('{midnightRecord}', '2026-03-29T00:00:00Z', '{typeId}', now()),
                       ('{lateRecord}', '2026-03-29T23:30:00Z', '{typeId}', now());
                """);
            await connection.CloseAsync();

            await using (var context = new HouseFlowDbContext(options))
                await context.GetService<IMigrator>().MigrateAsync(Migration);

            await using var after = new NpgsqlConnection(target.ConnectionString);
            await after.OpenAsync();
            // Read as text: no client-side conversion either.
            (await ScalarAsync(after, """SELECT "InstallDate"::text FROM "Devices" """)).Should().Be("2026-03-29");
            (await ScalarAsync(after, """SELECT "BaselineDueDate"::text FROM "Maintenances" """)).Should().Be("2026-10-25");
            (await ScalarAsync(after, $"""SELECT "Date"::text FROM "Interventions" WHERE "Id" = '{midnightRecord}' """)).Should().Be("2026-03-29");
            (await ScalarAsync(after, $"""SELECT "Date"::text FROM "Interventions" WHERE "Id" = '{lateRecord}' """)).Should().Be("2026-03-29");
            (await ScalarAsync(after, """
                SELECT count(*) FROM information_schema.columns
                WHERE table_schema = 'public' AND data_type = 'date'
                  AND (table_name, column_name) IN (('Interventions', 'Date'), ('Maintenances', 'BaselineDueDate'), ('Devices', 'InstallDate'))
                """)).Should().Be(3L);
            await after.CloseAsync();

            // Down: the UTC midnight of each day.
            await using (var context = new HouseFlowDbContext(options))
                await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

            await using var down = new NpgsqlConnection(target.ConnectionString);
            await down.OpenAsync();
            (await ScalarAsync(down, $"""SELECT to_char("Date" AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS') FROM "Interventions" WHERE "Id" = '{lateRecord}' """))
                .Should().Be("2026-03-29T00:00:00");
            (await ScalarAsync(down, """SELECT to_char("InstallDate" AT TIME ZONE 'UTC', 'YYYY-MM-DD"T"HH24:MI:SS') FROM "Devices" """))
                .Should().Be("2026-03-29T00:00:00");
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
