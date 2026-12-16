using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ArturRios.Billing.Testing;

namespace ArturRios.Billing.Moneta.Tests.Support;

/// <summary>Signs a delivery the way Moneta does, under Standard Webhooks, at a chosen time.</summary>
public sealed class MonetaSigner(string secret) : IWebhookSigner
{
    private readonly byte[] _key = Convert.FromBase64String(secret["whsec_".Length..]);

    /// <inheritdoc />
    public string SignatureHeaderName => "webhook-signature";

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Sign(string body, DateTimeOffset at) => Sign(body, at, IdOf(body));

    /// <summary>Signs with a given delivery id.</summary>
    public Dictionary<string, string> Sign(string body, DateTimeOffset at, string id)
    {
        var timestamp = at.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signature = Convert.ToBase64String(
            HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{id}.{timestamp}.{body}")));

        return new Dictionary<string, string>
        {
            ["webhook-id"] = id,
            ["webhook-timestamp"] = timestamp,
            ["webhook-signature"] = $"v1,{signature}"
        };
    }

    private static string IdOf(string body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);

            return document.RootElement.ValueKind == JsonValueKind.Object &&
                   document.RootElement.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String &&
                   id.GetString() is { Length: > 0 } value
                ? value
                : "msg_kit";
        }
        catch (JsonException)
        {
            return "msg_kit";
        }
    }
}
