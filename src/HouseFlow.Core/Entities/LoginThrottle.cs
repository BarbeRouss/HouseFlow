namespace HouseFlow.Core.Entities;

/// <summary>
/// Failed-login counter of one e-mail address (issue #539, audit finding F3). The key is a
/// keyed hash of the normalized address, never the address itself: third parties without an
/// account end up here too. Read and written with SQL only (atomic upsert), never through the
/// change tracker, so no audit entry is ever written for it. Rows without a failure for 24 hours
/// are purged by <c>DataRetentionJob</c>.
/// </summary>
public class LoginThrottle
{
    /// <summary>HMAC-SHA256 of the normalized e-mail (32 bytes).</summary>
    public required byte[] KeyHash { get; set; }

    /// <summary>Consecutive failures since the last success or the last 24 h without failure.</summary>
    public int FailureCount { get; set; }

    public DateTime LastFailureAt { get; set; }

    /// <summary>End of the current lock-out; null while the threshold is not reached.</summary>
    public DateTime? LockedUntil { get; set; }
}
