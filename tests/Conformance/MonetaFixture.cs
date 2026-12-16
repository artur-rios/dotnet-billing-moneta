using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Moneta.Tests.Support;
using ArturRios.Billing.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Moneta.Tests.Conformance;

/// <summary>
///     What the conformance kit checks the provider with: Moneta registered from settings mapping the kit's catalog,
///     every request routed to <see cref="MonetaStub" />, and what Moneta's App API documents.
/// </summary>
public sealed class MonetaFixture : IBillingProviderFixture
{
    /// <summary>The price ids the catalog maps to, in Moneta's form (UUIDs).</summary>
    public const string PlanMonthlyPriceId = "7d1c2b3a-0000-4000-8000-00000000a001";

    /// <summary>The kit plan's yearly price id.</summary>
    public const string PlanYearlyPriceId = "7d1c2b3a-0000-4000-8000-00000000a002";

    /// <summary>The kit product's price id.</summary>
    public const string ProductPriceId = "7d1c2b3a-0000-4000-8000-00000000a003";

    /// <summary>The Moneta coupon code the kit's coupon maps to.</summary>
    public const string MonetaCouponCode = "KITCOUPON";

    private readonly MonetaStub _stub = new();

    /// <summary>A sentinel Standard Webhooks secret, never a real one.</summary>
    public string WebhookSecret => "whsec_bW9uZXRhLWNvbmZvcm1hbmNlLXNlY3JldA==";

    /// <inheritdoc />
    public IBillingProviderStub Stub => _stub;

    /// <inheritdoc />
    public IWebhookSigner Signer =>
        throw new NotSupportedException("UC-11 signs webhooks the way Moneta does.");

    /// <inheritdoc />
    public ProviderCapabilities Capabilities { get; } = new()
    {
        Styles = new HashSet<CheckoutStyles> { CheckoutStyles.Hosted },
        CanCancelCheckout = true,
        SubscriptionStatuses =
        [
            new DocumentedStatus<SubscriptionStates>("Trialing", SubscriptionStates.Trialing),
            new DocumentedStatus<SubscriptionStates>("Active", SubscriptionStates.Active),
            new DocumentedStatus<SubscriptionStates>("PastDue", SubscriptionStates.PastDue),
            new DocumentedStatus<SubscriptionStates>("Suspended", SubscriptionStates.Unpaid),
            new DocumentedStatus<SubscriptionStates>("Canceled", SubscriptionStates.Canceled)
        ],
        CheckoutStatuses =
        [
            new DocumentedStatus<CheckoutStates>("Open", CheckoutStates.Open),
            new DocumentedStatus<CheckoutStates>("Processing", CheckoutStates.Processing),
            new DocumentedStatus<CheckoutStates>("Paid", CheckoutStates.Paid),
            new DocumentedStatus<CheckoutStates>("Failed", CheckoutStates.Failed),
            new DocumentedStatus<CheckoutStates>("Expired", CheckoutStates.Expired),
            new DocumentedStatus<CheckoutStates>("Canceled", CheckoutStates.Canceled)
        ],
        WebhookTolerance = TimeSpan.FromMinutes(5),
        Currencies = ["BRL", "USD"],
        TakesIdempotencyKeys = true
    };

    /// <inheritdoc />
    public void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions)
    {
        services.AddMonetaBilling(read, prefix, new MonetaRegistrationOptions { ProofOptions = proofOptions });
        services.AddHttpClient(MonetaBillingRegistration.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => _stub.Handler);
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        new Dictionary<string, string>
        {
            [$"{prefix}_MONETA_BASE_URL"] = "https://moneta.kit.example",
            [$"{prefix}_MONETA_API_KEY"] = "moneta-kit-api-key",
            [$"{prefix}_MONETA_WEBHOOK_SECRET"] = WebhookSecret,
            [$"{prefix}_MONETA_PRICE_IDS"] =
                $"{catalog.PlanCode}:{PlanMonthlyPriceId}:{PlanYearlyPriceId},{catalog.ProductCode}:{ProductPriceId}",
            [$"{prefix}_MONETA_COUPON_IDS"] = $"{catalog.CouponCode}:{MonetaCouponCode}",
            [$"{prefix}_MONETA_SUCCESS_URL"] = "https://app.kit.example/billing/done",
            [$"{prefix}_MONETA_CANCEL_URL"] = "https://app.kit.example/billing",
            [$"{prefix}_MONETA_RETURN_URL"] = "https://app.kit.example/account"
        };
}
