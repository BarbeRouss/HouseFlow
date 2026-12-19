using FluentAssertions;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HouseFlow.IntegrationTests.Pseudonymization;

/// <summary>
/// dbtools/clear.sql — what `dbtools restore` runs on an existing database before restoring
/// into it — against the real schema at the migration level of main: a database of its own,
/// created by the EF migrations, on the test server. (#508: the identity sequence of
/// DataProtectionKeys made the whole script fail, and staging with it.)
/// </summary>
[Collection("Integration")]
public class DbToolsClearTests
{
    private const string DatabaseName = "houseflow_dbtools_clear";

    private readonly IntegrationTestFixture _fixture;

    public DbToolsClearTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Clear_OnMigratedDatabase_EmptiesPublic_AndSucceedsAgainAfterMigratingAgain()
    {
        var connectionString = await CreateDatabaseAsync();
        var options = new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(connectionString).Options;

        // First restore over a database that already holds the schema (staging at each deployment).
        await MigrateAsync(options);
        await ClearAsync(connectionString);
        (await RelationsAsync(connectionString)).Should().BeEmpty("clear.sql empties everything public holds");

        // Second restore, the same way: the migrations ran again on top of the restored data.
        await MigrateAsync(options);
        (await RelationsAsync(connectionString)).Should().Contain("DataProtectionKeys")
            .And.Contain(r => r.EndsWith("_Id_seq"), "the model has identity columns, which is what this test is about");
        await ClearAsync(connectionString);
        (await RelationsAsync(connectionString)).Should().BeEmpty();
    }

    private async Task<string> CreateDatabaseAsync()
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

        return new NpgsqlConnectionStringBuilder(server.ConnectionString) { Database = DatabaseName, Pooling = false }.ConnectionString;
    }

    private static async Task MigrateAsync(DbContextOptions<HouseFlowDbContext> options)
    {
        await using var context = new HouseFlowDbContext(options);
        await context.Database.MigrateAsync();
    }

    private static async Task ClearAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        // `dbtools restore` runs it in one transaction with the restore (psql -1).
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand(ReadSql("clear.sql"), connection, transaction))
        {
            await command.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }

    private static async Task<List<string>> RelationsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            """
            SELECT c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname = 'public' AND c.relkind IN ('r', 'p', 'v', 'm', 'S')
            ORDER BY c.relname
            """, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var names = new List<string>();
        while (await reader.ReadAsync())
        {
            names.Add(reader.GetString(0));
        }
        return names;
    }

    private static string ReadSql(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "dbtools", name));
}
