using FluentAssertions;
using HouseFlow.API.BackgroundJobs;
using Npgsql;

namespace HouseFlow.UnitTests.BackgroundJobs;

public class DataSourceConnectionFactoryTests
{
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
