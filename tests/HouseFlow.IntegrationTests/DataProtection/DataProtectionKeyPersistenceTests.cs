using FluentAssertions;
using HouseFlow.API.Extensions;
using HouseFlow.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace HouseFlow.IntegrationTests.DataProtection;

/// <summary>
/// The Data Protection key ring is stored in the database (#503, ADR-005): what a first host protects, a second host
/// started later on the same database reads back, with the very same key. Each host is a container built with the
/// API's own registration (<see cref="DataProtectionSetup.AddHouseFlowDataProtection"/>) on a database of its own.
/// </summary>
[Collection("Integration")]
public class DataProtectionKeyPersistenceTests
{
    private const string DatabaseName = "houseflow_data_protection";
    private const string Purpose = "HouseFlow.Tests.DataProtection";

    private readonly IntegrationTestFixture _fixture;

    public DataProtectionKeyPersistenceTests(IntegrationTestFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ProtectedValue_SurvivesARestart_WithASingleKeyInTheDatabase()
    {
        var connectionString = await CreateMigratedDatabaseAsync();

        string protectedValue;
        await using (var firstHost = BuildHost(connectionString))
        {
            protectedValue = firstHost.GetRequiredService<IDataProtectionProvider>()
                .CreateProtector(Purpose).Protect("secret-value");
        }

        await using var secondHost = BuildHost(connectionString);
        secondHost.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(Purpose).Unprotect(protectedValue).Should().Be("secret-value");

        await using var context = new HouseFlowDbContext(
            new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(connectionString).Options);
        (await context.DataProtectionKeys.CountAsync()).Should().Be(1,
            "the second host reuses the key of the first instead of creating its own");
        (await context.AuditLogs.CountAsync(log => log.EntityType == "DataProtectionKey")).Should().Be(0,
            "the key material is a secret: it never reaches the audit trail");
    }

    private static ServiceProvider BuildHost(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<HouseFlowDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHouseFlowDataProtection();
        return services.BuildServiceProvider();
    }

    private async Task<string> CreateMigratedDatabaseAsync()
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
        await using var context = new HouseFlowDbContext(
            new DbContextOptionsBuilder<HouseFlowDbContext>().UseNpgsql(target.ConnectionString).Options);
        await context.Database.MigrateAsync();
        return target.ConnectionString;
    }
}
