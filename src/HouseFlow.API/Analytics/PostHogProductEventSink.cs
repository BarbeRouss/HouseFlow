using PostHog;
using PostHog.Features;

namespace HouseFlow.API.Analytics;

/// <summary>
/// Sends the events with the official PostHog .NET SDK: <c>Capture</c> only puts the event in the client's bounded
/// in-memory queue, a background loop sends it in batches, and the client flushes it when the host stops (the client
/// is a singleton owned by the container).
/// </summary>
public sealed class PostHogProductEventSink(IPostHogClient client, ILogger<PostHogProductEventSink> logger) : IProductEventSink
{
    public void Enqueue(string eventName, string distinctId, IReadOnlyDictionary<string, object> properties, DateTimeOffset? timestamp = null)
    {
        try
        {
            client.Capture(distinctId, eventName, new Dictionary<string, object>(properties), groups: null, flags: (FeatureFlagEvaluations?)null, timestamp);
        }
        catch (Exception e)
        {
            // Type only: an exception message could carry what the event holds.
            logger.LogDebug("Product event {EventName} not queued ({ExceptionType})", eventName, e.GetType().Name);
        }
    }
}
