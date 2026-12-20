namespace HouseFlow.Application.Interfaces;

/// <summary>
/// Per-account throttling of failed logins (issue #539). The key is the normalized e-mail,
/// whether or not it belongs to an account, so that the behaviour never reveals which addresses
/// are registered. State lives in the database: it holds across replicas and restarts.
/// </summary>
public interface ILoginThrottle
{
    /// <summary>Remaining lock-out of <paramref name="normalizedEmail"/>, or null when attempts are accepted.</summary>
    Task<TimeSpan?> GetRetryAfterAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts one failed attempt (atomic). An attempt that raced past <see cref="GetRetryAfterAsync"/>
    /// while a lock-out was already running neither counts nor extends it.
    /// </summary>
    Task RecordFailureAsync(string normalizedEmail, CancellationToken cancellationToken = default);

    /// <summary>Forgets the failures of <paramref name="normalizedEmail"/> (successful login).</summary>
    Task ResetAsync(string normalizedEmail, CancellationToken cancellationToken = default);
}
