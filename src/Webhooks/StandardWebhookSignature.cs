using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace ArturRios.Billing.Moneta.Webhooks;

/// <summary>
///     Standard Webhooks authentication, as Moneta signs its deliveries: the HMAC-SHA256 of
///     <c>"{webhook-id}.{webhook-timestamp}.{body}"</c>, keyed by the secret's base64 part, in one or more
///     <c>v1,&lt;base64&gt;</c> signatures (FR-WH-01 – FR-WH-07).
/// </summary>
internal static class StandardWebhookSignature
{
    /// <summary>The header carrying the delivery's id, equal to the event's.</summary>
    public const string IdHeader = "webhook-id";

    /// <summary>The header carrying when the delivery was signed, in Unix seconds.</summary>
    public const string TimestampHeader = "webhook-timestamp";

    /// <summary>The header carrying the signatures, space-separated.</summary>
    public const string SignatureHeader = "webhook-signature";

    /// <summary>How far the signing time may be from now, either way.</summary>
    public static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     Whether the request is Moneta's: every header present, the timestamp a whole number of seconds within
    ///     <see cref="Tolerance" /> of <paramref name="now" />, and a <c>v1</c> signature matching, compared in constant
    ///     time. Never throws.
    /// </summary>
    /// <param name="headers">The request's headers, in any case.</param>
    /// <param name="body">The raw body.</param>
    /// <param name="now">The time to check the timestamp against.</param>
    /// <param name="key">The secret's decoded key.</param>
    /// <param name="id">The delivery's id when authentic.</param>
    public static bool Verify(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now,
        byte[] key, out string id)
    {
        id = "";

        if (Header(headers, IdHeader) is not { } deliveryId || Header(headers, TimestampHeader) is not { } timestamp ||
            Header(headers, SignatureHeader) is not { } signatures ||
            !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ||
            seconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds() ||
            !WebhookClock.IsWithin(DateTimeOffset.FromUnixTimeSeconds(seconds), now, Tolerance))
        {
            return false;
        }

        var expected = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes($"{deliveryId}.{timestamp}.{body}"));
        var matched = false;

        foreach (var signature in signatures.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!signature.StartsWith("v1,", StringComparison.Ordinal))
            {
                continue;
            }

            var encoded = signature[3..];
            var candidate = new byte[encoded.Length];

            if (Convert.TryFromBase64String(encoded, candidate, out var written))
            {
                matched |= SignatureComparison.FixedTimeEquals(expected, candidate.AsSpan(0, written));
            }
        }

        id = matched ? deliveryId : "";

        return matched;
    }

    /// <summary>Signs a delivery as Moneta does: the <c>v1,&lt;base64&gt;</c> signature.</summary>
    public static string Sign(byte[] key, string id, long timestamp, string body) =>
        "v1," + Convert.ToBase64String(HMACSHA256.HashData(key,
            Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{id}.{timestamp}.{body}"))));

    private static string? Header(IReadOnlyDictionary<string, string> headers, string name)
    {
        if (headers is null)
        {
            return null;
        }

        if (headers.TryGetValue(name, out var exact))
        {
            return string.IsNullOrWhiteSpace(exact) ? null : exact.Trim();
        }

        foreach (var (key, value) in headers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase))
            {
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }

        return null;
    }
}
