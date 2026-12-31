using System.Text.Json;

namespace WebhookDemo;

public sealed record ProcessResult(int StatusCode, string Body);

/// <summary>
/// The whole handler: verify, parse, apply, answer. Order matters — the signature is checked against the
/// raw body before anything is deserialized, so a forged payload never reaches the JSON parser.
/// </summary>
public sealed class EventProcessor(EventStore store, string secret, Func<DateTimeOffset> clock)
{
    public EventStore Store => store;

    public ProcessResult Handle(string? signatureHeader, string rawBody)
    {
        if (!StripeSignature.IsValid(signatureHeader, rawBody, secret, clock()))
            return new ProcessResult(400, "invalid signature");

        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(rawBody);
            root = doc.RootElement.Clone();
        }
        catch (JsonException)
        {
            return new ProcessResult(400, "invalid json");
        }

        if (!root.TryGetProperty("id", out var idEl) || idEl.GetString() is not { Length: > 0 } eventId)
            return new ProcessResult(400, "missing event id");

        var type = root.TryGetProperty("type", out var typeEl) ? typeEl.GetString() ?? "" : "";
        var created = root.TryGetProperty("created", out var createdEl) && createdEl.TryGetInt64(out var c) ? c : 0;

        var obj = root.TryGetProperty("data", out var dataEl) && dataEl.TryGetProperty("object", out var o) ? o : default;
        var subscriptionId = obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty("id", out var subEl)
            ? subEl.GetString() ?? ""
            : "";
        var status = obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty("status", out var statusEl)
            ? statusEl.GetString() ?? ""
            : "";

        if (string.IsNullOrEmpty(subscriptionId))
            return new ProcessResult(200, "ignored: not a subscription event");

        var outcome = store.Apply(eventId, type, subscriptionId, status, created);
        return outcome switch
        {
            ApplyOutcome.Applied => new ProcessResult(200, "applied"),
            ApplyOutcome.Duplicate => new ProcessResult(200, "duplicate"),
            _ => new ProcessResult(200, "out-of-order: recorded, state kept")
        };
    }
}
