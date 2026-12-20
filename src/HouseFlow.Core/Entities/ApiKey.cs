using HouseFlow.Core.Enums;

namespace HouseFlow.Core.Entities;

public class ApiKey
{
    public Guid Id { get; set; }
    public required Guid UserId { get; set; }
    public required string Name { get; set; }
    public required string Prefix { get; set; }
    public required string KeyHash { get; set; }
    public ApiKeyScope Scope { get; set; } = ApiKeyScope.ReadWrite;
    public DateTime CreatedAt { get; set; }
    public string? CreatedByIp { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    /// <summary>UTC. <c>null</c> = never expires (#540); computed by the server at creation.</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Not revoked, and not expired at <paramref name="now"/> (UTC). A key is expired at <c>ExpiresAt</c> exactly.</summary>
    public bool IsUsableAt(DateTime now) => RevokedAt == null && (ExpiresAt == null || ExpiresAt > now);

    // Navigation property
    public User? User { get; set; }
}
