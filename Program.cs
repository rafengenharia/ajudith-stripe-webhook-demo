using WebhookDemo;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var secret = Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET");
if (string.IsNullOrWhiteSpace(secret))
{
    Console.Error.WriteLine("Set STRIPE_WEBHOOK_SECRET to a test-mode webhook secret (whsec_test_...).");
    Console.Error.WriteLine("This demo never accepts a live key.");
    return 1;
}
if (secret.StartsWith("whsec_live_", StringComparison.Ordinal))
{
    Console.Error.WriteLine("Live secret refused: this demo is test mode only.");
    return 1;
}

var store = new EventStore();
var processor = new EventProcessor(store, secret, () => DateTimeOffset.UtcNow);

app.MapPost("/webhook/stripe", async (HttpRequest request) =>
{
    using var reader = new StreamReader(request.Body);
    var rawBody = await reader.ReadToEndAsync();

    // Fail loudly on purpose: a non-2xx makes Stripe retry, and the retry is safe because the effect
    // is written under the event id.
    try
    {
        var result = processor.Handle(request.Headers["Stripe-Signature"], rawBody);
        return Results.Text(result.Body, statusCode: result.StatusCode);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "handler failed");
        return Results.Text("handler failed, retry", statusCode: 500);
    }
});

app.MapGet("/state/{subscriptionId}", (string subscriptionId) =>
    store.Subscriptions.TryGetValue(subscriptionId, out var state)
        ? Results.Json(state)
        : Results.NotFound());

app.MapGet("/state", () => Results.Json(store.Subscriptions.Values));

app.MapGet("/health", () => Results.Text("ok"));

app.Run();
return 0;
