namespace HouseFlow.API.Analytics;

/// <summary>
/// Where the server-side product events go (issue #451). A small seam in front of the PostHog client, so the code that
/// builds events is tested without a network and a later server-side use (feature flags) reuses the same client.
/// </summary>
public interface IProductEventSink
{
    /// <summary>
    /// Queues an event and returns at once: no network call on the caller's path, and it never throws. An event that
    /// cannot be queued (unavailable service, full queue) is lost on purpose: measuring never slows down nor breaks
    /// what is measured.
    /// </summary>
    void Enqueue(string eventName, string distinctId, IReadOnlyDictionary<string, object> properties, DateTimeOffset? timestamp = null);
}

/// <summary>No project token configured (everything but production): nothing is built, nothing is sent.</summary>
public sealed class NullProductEventSink : IProductEventSink
{
    public void Enqueue(string eventName, string distinctId, IReadOnlyDictionary<string, object> properties, DateTimeOffset? timestamp = null)
    {
    }
}
