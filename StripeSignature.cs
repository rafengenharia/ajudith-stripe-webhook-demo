using System.Security.Cryptography;
using System.Text;

namespace WebhookDemo;

/// <summary>
/// Stripe's signature scheme, written out so the moving parts are visible:
/// header "t=timestamp,v1=signature", HMAC-SHA256 over "timestamp.payload", constant-time compare,
/// and a tolerance window so a captured request cannot be replayed days later.
/// </summary>
public static class StripeSignature
{
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    public static bool TryParse(string? header, out long timestamp, out IReadOnlyList<string> signatures)
    {
        timestamp = 0;
        signatures = Array.Empty<string>();
        if (string.IsNullOrWhiteSpace(header)) return false;

        var sigs = new List<string>();
        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length != 2) continue;
            if (kv[0] == "t" && long.TryParse(kv[1], out var t)) timestamp = t;
            else if (kv[0] == "v1") sigs.Add(kv[1]);
        }

        signatures = sigs;
        return timestamp != 0 && sigs.Count > 0;
    }

    public static string Compute(string secret, long timestamp, string payload)
    {
        var signedPayload = $"{timestamp}.{payload}";
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool IsValid(
        string? header,
        string payload,
        string secret,
        DateTimeOffset now,
        TimeSpan? tolerance = null)
    {
        if (!TryParse(header, out var timestamp, out var signatures)) return false;

        var window = tolerance ?? DefaultTolerance;
        var age = now - DateTimeOffset.FromUnixTimeSeconds(timestamp);
        if (age > window || age < -window) return false;

        var expected = Encoding.UTF8.GetBytes(Compute(secret, timestamp, payload));
        foreach (var candidate in signatures)
        {
            var actual = Encoding.UTF8.GetBytes(candidate);
            if (actual.Length == expected.Length && CryptographicOperations.FixedTimeEquals(actual, expected))
                return true;
        }

        return false;
    }
}
