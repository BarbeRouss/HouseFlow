using System.Text.Json;
using HouseFlow.API.Analytics;

namespace HouseFlow.UnitTests.Mcp;

public sealed record SentEvent(string Name, string DistinctId, IReadOnlyDictionary<string, object> Properties, DateTimeOffset? Timestamp);

/// <summary>A sink that keeps what it receives, for the tests of the product events (#451). No network.</summary>
public sealed class RecordingSink : IProductEventSink
{
    private readonly List<SentEvent> _events = [];

    public IReadOnlyList<SentEvent> Events { get { lock (_events) return [.. _events]; } }

    public void Enqueue(string eventName, string distinctId, IReadOnlyDictionary<string, object> properties, DateTimeOffset? timestamp = null)
    {
        lock (_events) _events.Add(new SentEvent(eventName, distinctId, new Dictionary<string, object>(properties), timestamp));
    }

    /// <summary>Everything that was sent, as one JSON text: to look for a value that must not be there.</summary>
    public string Everything() => JsonSerializer.Serialize(Events);
}

public sealed class ThrowingSink : IProductEventSink
{
    public void Enqueue(string eventName, string distinctId, IReadOnlyDictionary<string, object> properties, DateTimeOffset? timestamp = null) =>
        throw new InvalidOperationException("PostHog is down");
}
