using FluentAssertions;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace HouseFlow.IntegrationTests.Migrations;

/// <summary>
/// The <c>RenameMaintenanceVocabulary</c> migration (#465) renames tables, columns, keys and indexes; it must never
/// drop and recreate them. A database at the previous migration level, holding data, is migrated to this migration
/// and every row is still there, with the same ids. (Migrating on to the latest level is not done here: later
/// migrations reshape the maintenance columns, and have their own test.)
/// </summary>
[Collection("Integration")]
public class RenameMaintenanceVocabularyMigrationTests
{
    private const string PreviousMigration = "20261211142542_AddMaintenanceTypeAnchorYear";
    private const string RenameMigration = "20261218081912_RenameMaintenanceVocabulary";
    private const string DatabaseName = "houseflow_rename_vocabulary_test";

    private readonly IntegrationTestFixture _fixture;

    public RenameMaintenanceVocabularyMigrationTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrate_FromThePreviousLevel_KeepsEveryRowWithItsId()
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
        var options = new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(target.ConnectionString).Options;
        var userId = Guid.NewGuid();
        var houseId = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var maintenanceId = Guid.NewGuid();
        var interventionId = Guid.NewGuid();

        try
        {
            await using (var context = new HouseFlowDbContext(options))
            {
                await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

                await using var connection = new NpgsqlConnection(target.ConnectionString);
                await connection.OpenAsync();
                await ExecuteAsync(connection, $"""
                    INSERT INTO "Users" ("Id", "Email", "FirstName", "LastName", "PasswordHash", "CreatedAt")
                    VALUES ('{userId}', 'rename.{userId:N}@example.com', 'Rename', 'Test', 'x', now());
                    INSERT INTO "Houses" ("Id", "Name", "ColorKey", "UserId", "CreatedAt")
                    VALUES ('{houseId}', 'Maison', 'blue', '{userId}', now());
                    INSERT INTO "Devices" ("Id", "Name", "Type", "HouseId", "CreatedAt")
                    VALUES ('{deviceId}', 'Chaudière', 'Heating', '{houseId}', now());
                    INSERT INTO "HouseMembers" ("Id", "Role", "CanLogMaintenance", "CanViewCosts", "HouseId", "UserId", "CreatedAt")
                    VALUES ('{Guid.NewGuid()}', 'Tenant', false, true, '{houseId}', '{userId}', now());
                    INSERT INTO "MaintenanceTypes" ("Id", "Name", "Periodicity", "ScheduleMode", "DeviceId", "CreatedAt")
                    VALUES ('{maintenanceId}', 'Entretien annuel', 3, 0, '{deviceId}', now());
                    INSERT INTO "MaintenanceInstances" ("Id", "Date", "Cost", "Provider", "Notes", "MaintenanceTypeId", "CreatedAt")
                    VALUES ('{interventionId}', '2026-05-01T00:00:00Z', 120.50, 'Plombier', 'RAS', '{maintenanceId}', now());
                    """);

                await context.GetService<IMigrator>().MigrateAsync(RenameMigration);
            }

            await using var verify = new HouseFlowDbContext(options);
            // The model is at the latest level, the database at the rename one: project the columns the rename level has.
            (await verify.Database.GetAppliedMigrationsAsync()).Last().Should().Be(RenameMigration);

            var maintenance = await verify.Maintenances.AsNoTracking()
                .Select(m => new { m.Id, m.Name, m.DeviceId })
                .SingleAsync();
            maintenance.Id.Should().Be(maintenanceId);
            maintenance.Name.Should().Be("Entretien annuel");
            maintenance.DeviceId.Should().Be(deviceId);

            // Without the Date column: the model has moved on to a date column, the database is still at the rename level.
            var intervention = await verify.Interventions.AsNoTracking()
                .Select(i => new { i.Id, i.MaintenanceId, i.Cost, i.Provider, i.Notes })
                .SingleAsync();
            intervention.Id.Should().Be(interventionId);
            intervention.MaintenanceId.Should().Be(maintenanceId);
            intervention.Cost.Should().Be(120.50m);
            intervention.Provider.Should().Be("Plombier");
            intervention.Notes.Should().Be("RAS");

            (await verify.HouseMembers.AsNoTracking().SingleAsync()).CanLogInterventions.Should().BeFalse();

            // The relation still works end to end, and the old names are gone.
            (await verify.Maintenances.Select(m => m.Interventions.Select(i => i.Id).ToList()).SingleAsync())
                .Should().ContainSingle().Which.Should().Be(interventionId);
            await using var connection2 = new NpgsqlConnection(target.ConnectionString);
            await connection2.OpenAsync();
            (await ScalarAsync(connection2, """
                SELECT count(*) FROM information_schema.tables
                WHERE table_schema = 'public' AND table_name IN ('MaintenanceTypes', 'MaintenanceInstances')
                """)).Should().Be(0L);
            (await ScalarAsync(connection2, """
                SELECT count(*) FROM pg_constraint
                WHERE conname IN ('PK_Maintenances', 'FK_Maintenances_Devices_DeviceId', 'PK_Interventions',
                                  'FK_Interventions_Maintenances_MaintenanceId')
                """)).Should().Be(4L);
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
