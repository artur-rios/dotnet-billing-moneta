using System.Text.Json;
using ArturRios.Billing.Moneta.Client;
using ArturRios.Billing.Moneta.Registration;

namespace ArturRios.Billing.Moneta.Webhooks;

/// <summary>
///     Reads one of Moneta's webhook deliveries into a neutral reading, after authenticating it (UC-11). It acts on
///     nothing and never throws for anything in the request.
/// </summary>
internal sealed class MonetaWebhookReader(MonetaOptions options, ReferenceProofOptions proofOptions)
{
    private const string CheckoutPaid = "checkout.paid";
    private const string SubscriptionPrefix = "subscription.";

    private readonly byte[] _key = MonetaSettingRules.WebhookKey(options.WebhookSecret);

    /// <summary>Invalid, Unreadable, or one Event.</summary>
    public WebhookReading Read(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now)
    {
        if (body is null || !StandardWebhookSignature.Verify(headers, body, now, _key, out var eventId))
        {
            return WebhookReading.Invalid.Instance;
        }

        try
        {
            return ReadBody(eventId, body) is { } billingEvent
                ? new WebhookReading.Event(billingEvent)
                : WebhookReading.Unreadable.Instance;
        }
        catch (Exception failure) when (failure is JsonException or ArgumentException or InvalidOperationException
                                            or FormatException)
        {
            return WebhookReading.Unreadable.Instance;
        }
    }

    private BillingProviderEvent? ReadBody(string eventId, string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("id", out var id) || id.ValueKind != JsonValueKind.String ||
            !root.TryGetProperty("type", out var typeField) || typeField.GetString() is not { Length: > 0 } type ||
            !root.TryGetProperty("createdAt", out var createdAt) || !createdAt.TryGetDateTimeOffset(out var occurredAt) ||
            !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (type.StartsWith(SubscriptionPrefix, StringComparison.Ordinal))
        {
            var subscription = data.Deserialize<MonetaSubscription>(MonetaClient.Json);

            return subscription is { Usable: true }
                ? new BillingProviderEvent(eventId, type, occurredAt,
                    subscription: MonetaMapping.Subscription(subscription, options.Prices, options.WebhookSecret,
                        proofOptions))
                : null;
        }

        if (type == CheckoutPaid && data.Deserialize<MonetaCheckout>(MonetaClient.Json) is
            { SubscriptionId: null } checkout)
        {
            return Purchase(checkout) is { } purchase
                ? new BillingProviderEvent(eventId, type, occurredAt, purchase: purchase)
                : null;
        }

        return new BillingProviderEvent(eventId, type, occurredAt);
    }

    private ProviderPurchase? Purchase(MonetaCheckout checkout)
    {
        if (string.IsNullOrWhiteSpace(checkout.Id) || checkout.Quantity is not >= 1 || checkout.Total is not { } total ||
            string.IsNullOrWhiteSpace(checkout.Currency))
        {
            return null;
        }

        var product = checkout.PriceId is null ? null : options.Prices.Find(checkout.PriceId);

        return new ProviderPurchase
        {
            Id = checkout.Id,
            CustomerId = checkout.CustomerId,
            ProductCode = product is { Cycle: null } ? product.Code : null,
            Quantity = checkout.Quantity.Value,
            Amount = total,
            CurrencyCode = checkout.Currency,
            Reference = ReferenceProof.ReadVerified(checkout.Metadata, options.WebhookSecret, proofOptions)
        };
    }
}
