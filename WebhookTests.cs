using WebhookDemo;
using Xunit;

namespace WebhookDemo.Tests;

public class WebhookTests
{
    private const string Secret = "whsec_test_demo_secret";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);

    private static string Body(string eventId, string type, string subId, string status, long created) =>
        "{\"id\":\"" + eventId + "\",\"type\":\"" + type + "\",\"created\":" + created +
        ",\"data\":{\"object\":{\"id\":\"" + subId + "\",\"status\":\"" + status + "\"}}}";

    private static string Header(string payload, long? timestamp = null, string? secret = null)
    {
        var ts = timestamp ?? Now.ToUnixTimeSeconds();
        return $"t={ts},v1={StripeSignature.Compute(secret ?? Secret, ts, payload)}";
    }

    private static EventProcessor NewProcessor() => new(new EventStore(), Secret, () => Now);

    [Fact]
    public void ValidSignature_IsAccepted()
    {
        var payload = Body("evt_1", "customer.subscription.created", "sub_1", "active", 100);
        var result = NewProcessor().Handle(Header(payload), payload);
        Assert.Equal(200, result.StatusCode);
        Assert.Equal("applied", result.Body);
    }

    [Fact]
    public void TamperedPayload_IsRejected()
    {
        var payload = Body("evt_1", "customer.subscription.created", "sub_1", "active", 100);
        var header = Header(payload);
        var tampered = payload.Replace("\"active\"", "\"canceled\"");

        var result = NewProcessor().Handle(header, tampered);
        Assert.Equal(400, result.StatusCode);
        Assert.Equal("invalid signature", result.Body);
    }

    [Fact]
    public void OldTimestamp_IsRejected()
    {
        var payload = Body("evt_1", "customer.subscription.created", "sub_1", "active", 100);
        var old = Now.AddMinutes(-10).ToUnixTimeSeconds();

        var result = NewProcessor().Handle(Header(payload, old), payload);
        Assert.Equal(400, result.StatusCode);
    }

    [Fact]
    public void DuplicateDelivery_AppliesOnce()
    {
        var processor = NewProcessor();
        var payload = Body("evt_1", "customer.subscription.updated", "sub_1", "past_due", 100);

        Assert.Equal("applied", processor.Handle(Header(payload), payload).Body);
        Assert.Equal("duplicate", processor.Handle(Header(payload), payload).Body);
    }

    [Fact]
    public void ConcurrentDuplicates_ApplyOnce()
    {
        var store = new EventStore();
        var processor = new EventProcessor(store, Secret, () => Now);
        var payload = Body("evt_1", "customer.subscription.updated", "sub_1", "past_due", 100);

        var results = new string[16];
        Parallel.For(0, 16, i => results[i] = processor.Handle(Header(payload), payload).Body);

        Assert.Single(results, r => r == "applied");
        Assert.Equal(15, results.Count(r => r == "duplicate"));
        Assert.Single(store.Subscriptions);
    }

    [Fact]
    public void LateEvent_DoesNotOverwriteNewerState()
    {
        var processor = NewProcessor();

        // Newer event first: the subscription was reactivated at t=200.
        var newer = Body("evt_2", "customer.subscription.updated", "sub_1", "active", 200);
        Assert.Equal("applied", processor.Handle(Header(newer), newer).Body);

        // The retried cancel from t=100 arrives afterwards and must not win.
        var older = Body("evt_1", "customer.subscription.deleted", "sub_1", "canceled", 100);
        var result = processor.Handle(Header(older), older);
        Assert.Equal(200, result.StatusCode);
        Assert.StartsWith("out-of-order", result.Body);

        var state = processor.Store.Subscriptions["sub_1"];
        Assert.Equal("active", state.Status);
        Assert.Equal("evt_2", state.LastEventId);
    }

    [Fact]
    public void SameTimestampDifferentEvent_IsApplied()
    {
        var processor = NewProcessor();
        var a = Body("evt_a", "customer.subscription.updated", "sub_1", "past_due", 100);
        var b = Body("evt_b", "customer.subscription.updated", "sub_1", "active", 100);

        Assert.Equal("applied", processor.Handle(Header(a), a).Body);
        Assert.Equal("applied", processor.Handle(Header(b), b).Body);
        Assert.Equal("active", processor.Store.Subscriptions["sub_1"].Status);
    }

    [Fact]
    public void MissingSignature_IsRejected()
    {
        var payload = Body("evt_1", "customer.subscription.created", "sub_1", "active", 100);
        Assert.Equal(400, NewProcessor().Handle(null, payload).StatusCode);
    }

}
