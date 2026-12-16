using System.Text.Json;

namespace ArturRios.Billing.Moneta.Tests.Support;

/// <summary>Moneta's App API answers, in the shapes of moneta-docs §5.11 App API Payloads.</summary>
internal static class MonetaPayloads
{
    public const string CheckoutId = "c4a1d2e3-0000-4000-8000-0000000000c1";
    public const string CustomerId = "c4a1d2e3-0000-4000-8000-0000000000a1";
    public const string SubscriptionId = "c4a1d2e3-0000-4000-8000-0000000000b1";

    public static readonly DateTimeOffset ExpiresAt = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    /// <summary>A <c>DataOutput</c> carrying <paramref name="data" />.</summary>
    public static string Ok(object? data) => JsonSerializer.Serialize(new
    {
        data,
        messages = new[] { "moneta.ok" },
        errors = Array.Empty<string>(),
        success = true,
        timestamp = "2026-12-16T12:00:00Z"
    });

    /// <summary>A refusal: <c>data</c> null and <paramref name="errors" />, the main one first.</summary>
    public static string Refused(params string[] errors) => JsonSerializer.Serialize(new
    {
        data = (object?)null,
        messages = Array.Empty<string>(),
        errors,
        success = errors.Length == 0
    });

    /// <summary>A Checkout object.</summary>
    public static Dictionary<string, object?> Checkout(string state = "Open", string? priceId = null,
        string? subscriptionId = null, string? url = "https://moneta.example.com/checkout/" + CheckoutId) => new()
        {
            ["id"] = CheckoutId,
            ["url"] = url,
            ["state"] = state,
            ["priceId"] = priceId ?? "7d1c2b3a-0000-4000-8000-00000000a001",
            ["quantity"] = 1,
            ["couponCode"] = null,
            ["customerId"] = null,
            ["email"] = null,
            ["reference"] = "order-1",
            ["metadata"] = new Dictionary<string, string>(),
            ["currency"] = null,
            ["total"] = null,
            ["successUrl"] = "https://app.example.com/billing/done",
            ["cancelUrl"] = "https://app.example.com/billing",
            ["expiresAt"] = ExpiresAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ["subscriptionId"] = subscriptionId,
            ["billId"] = null
        };

    /// <summary>A Subscription object.</summary>
    public static Dictionary<string, object?> Subscription(string state = "Active") => new()
    {
        ["id"] = SubscriptionId,
        ["customerId"] = CustomerId,
        ["priceId"] = "0b1f6f3e-0000-4000-8000-000000000002",
        ["quantity"] = 2,
        ["couponCode"] = null,
        ["currency"] = "BRL",
        ["state"] = state,
        ["givesAccess"] = state != "Canceled",
        ["currentPeriodStart"] = "2026-12-01T12:00:00Z",
        ["currentPeriodEnd"] = "2027-12-01T12:00:00Z",
        ["trialEnd"] = null,
        ["cancelAtPeriodEnd"] = false,
        ["canceledAt"] = null,
        ["suspendedAt"] = null,
        ["scheduledPriceId"] = null,
        ["scheduledQuantity"] = null,
        ["metadata"] = new Dictionary<string, string>()
    };
}
