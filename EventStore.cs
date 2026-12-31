using System.Collections.Concurrent;

namespace WebhookDemo;

public sealed record SubscriptionState(string Id, string Status, long LastEventCreated, string LastEventId);

public enum ApplyOutcome
{
    Applied,
    Duplicate,
    OutOfOrder
}

/// <summary>
/// In-memory store for the demo. Two maps: the set of event ids already seen, and the state per
/// subscription with the timestamp of the last event applied to it. A real deployment puts both in the
/// same database transaction as the side effect.
/// </summary>
public sealed class EventStore
{
    private readonly ConcurrentDictionary<string, byte> _seen = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SubscriptionState> _subscriptions = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public IReadOnlyDictionary<string, SubscriptionState> Subscriptions => _subscriptions;

    public ApplyOutcome Apply(string eventId, string type, string subscriptionId, string status, long created)
    {
        lock (_gate)
        {
            // 1. Deduplicate by event id. The same event delivered twice, or twice at once, lands here.
            if (!_seen.TryAdd(eventId, 0)) return ApplyOutcome.Duplicate;

            // 2. Order by the event's own created timestamp, not by arrival time.
            if (_subscriptions.TryGetValue(subscriptionId, out var current))
            {
                if (created < current.LastEventCreated) return ApplyOutcome.OutOfOrder;
                if (created == current.LastEventCreated && current.LastEventId == eventId) return ApplyOutcome.Duplicate;
            }

            var nextStatus = type switch
            {
                "customer.subscription.deleted" => "canceled",
                "customer.subscription.updated" or "customer.subscription.created" => status,
                _ => current?.Status ?? status
            };

            _subscriptions[subscriptionId] = new SubscriptionState(subscriptionId, nextStatus, created, eventId);
            return ApplyOutcome.Applied;
        }
    }

    public bool HasSeen(string eventId) => _seen.ContainsKey(eventId);
}
