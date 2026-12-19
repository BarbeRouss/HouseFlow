using HouseFlow.Infrastructure.Data;
using Microsoft.AspNetCore.DataProtection;

namespace HouseFlow.API.Extensions;

/// <summary>
/// ASP.NET Core Data Protection of the API (issue #503, ADR-005): the key ring lives in the database, so that a restart or a
/// new revision keeps the keys instead of creating new ones, and every replica shares them.
/// </summary>
public static class DataProtectionSetup
{
    /// <summary>Application name shared by every instance: keys are isolated per application name, so it must never vary.</summary>
    public const string ApplicationName = "HouseFlow";

    /// <summary>
    /// Persists the key ring in <c>DataProtectionKeys</c> through <see cref="HouseFlowDbContext"/>. The keys are stored
    /// unencrypted (ADR-005): they are secrets, purged from the pseudonymized dumps and never audited.
    /// </summary>
    public static IServiceCollection AddHouseFlowDataProtection(this IServiceCollection services)
    {
        services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<HouseFlowDbContext>();
        return services;
    }
}
