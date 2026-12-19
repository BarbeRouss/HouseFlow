using Hangfire.PostgreSql;
using Npgsql;

namespace HouseFlow.API.BackgroundJobs;

/// <summary>
/// Hands Hangfire its PostgreSQL connections from the application's shared <see cref="NpgsqlDataSource"/>.
/// The data source owns the password provider (Entra ID token renewed periodically), so every new
/// connection authenticates with a fresh token — Hangfire must never hold a token of its own, which
/// would be frozen at startup and rejected once it expires (#504).
/// </summary>
public sealed class DataSourceConnectionFactory(NpgsqlDataSource dataSource) : IConnectionFactory
{
    public NpgsqlConnection GetOrCreateConnection() => dataSource.CreateConnection();
}
