using System.Security.Cryptography;
using System.Text;
using HouseFlow.Application.Common;
using HouseFlow.Application.Interfaces;
using HouseFlow.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace HouseFlow.Infrastructure.Auth;

/// <summary>
/// <see cref="ILoginThrottle"/> over the <c>LoginThrottles</c> table (issue #539). Everything goes
/// through SQL, outside the change tracker: no audit entry, and one atomic statement per failure.
/// The key is an HMAC-SHA256 of the normalized e-mail under a sub-key derived (HKDF) from
/// <c>Jwt:Key</c> — the pattern of the OAuth keys, no new secret to provision. Rotating
/// <c>Jwt:Key</c> resets the counters, which is acceptable.
/// </summary>
public class LoginThrottle : ILoginThrottle
{
    public const string KeyDerivationInfo = "houseflow/login-throttle";

    private readonly HouseFlowDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;

    public LoginThrottle(HouseFlowDbContext context, IConfiguration configuration, TimeProvider timeProvider)
    {
        _context = context;
        _configuration = configuration;
        _timeProvider = timeProvider;
    }

    public async Task<TimeSpan?> GetRetryAfterAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var key = KeyOf(normalizedEmail);
        var now = Now();

        var lockedUntil = await _context.LoginThrottles
            .AsNoTracking()
            .Where(t => t.KeyHash == key && t.LockedUntil > now)
            .Select(t => t.LockedUntil)
            .FirstOrDefaultAsync(cancellationToken);

        return lockedUntil is { } until ? until - now : null;
    }

    public async Task RecordFailureAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var key = KeyOf(normalizedEmail);
        var now = Now();
        var resetBefore = now - LoginThrottlePolicy.ResetAfter;
        var threshold = LoginThrottlePolicy.Threshold;
        var firstDelay = LoginThrottlePolicy.FirstDelayMinutes;
        var maxDelay = LoginThrottlePolicy.MaxDelayMinutes;

        // One atomic upsert. A first failure inserts (count 1, no lock-out: the threshold is above 1).
        // On conflict the row is locked and the WHERE re-evaluated on its latest version (READ
        // COMMITTED): a failure arriving while a lock-out runs updates nothing, so it neither counts
        // nor extends the delay. The new count restarts at 1 after 24 h without failure; from the
        // threshold on, the lock-out is firstDelay * 2^(count - threshold) minutes, capped.
        // LEAST caps the exponent first so that the power never overflows.
        await _context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "LoginThrottles" AS t ("KeyHash", "FailureCount", "LastFailureAt", "LockedUntil")
            VALUES ({key}, 1, {now}, NULL)
            ON CONFLICT ("KeyHash") DO UPDATE SET
              "FailureCount" = CASE WHEN t."LastFailureAt" < {resetBefore} THEN 1 ELSE t."FailureCount" + 1 END,
              "LastFailureAt" = {now},
              "LockedUntil" = CASE
                WHEN (CASE WHEN t."LastFailureAt" < {resetBefore} THEN 1 ELSE t."FailureCount" + 1 END) >= {threshold}
                THEN {now} + interval '1 minute' * LEAST(
                  {firstDelay}::double precision * power(2::double precision,
                    LEAST((CASE WHEN t."LastFailureAt" < {resetBefore} THEN 1 ELSE t."FailureCount" + 1 END) - {threshold}, 10)),
                  {maxDelay}::double precision)
                ELSE NULL END
            WHERE t."LockedUntil" IS NULL OR t."LockedUntil" <= {now}
            """, cancellationToken);
    }

    public async Task ResetAsync(string normalizedEmail, CancellationToken cancellationToken = default)
    {
        var key = KeyOf(normalizedEmail);
        await _context.LoginThrottles.Where(t => t.KeyHash == key).ExecuteDeleteAsync(cancellationToken);
    }

    private DateTime Now() => _timeProvider.GetUtcNow().UtcDateTime;

    private byte[] KeyOf(string normalizedEmail) =>
        Fingerprint(_configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT Key not configured"), normalizedEmail);

    /// <summary>The row key of <paramref name="normalizedEmail"/>: HMAC-SHA256 under the HKDF sub-key of <paramref name="jwtKey"/>.</summary>
    public static byte[] Fingerprint(string jwtKey, string normalizedEmail)
    {
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, Encoding.UTF8.GetBytes(jwtKey), 32,
            info: Encoding.UTF8.GetBytes(KeyDerivationInfo));
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(normalizedEmail));
    }
}
