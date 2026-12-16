using ArturRios.Billing.Moneta.Tests.Support;
using ArturRios.Billing.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Moneta.Tests.Conformance;

/// <summary>
///     What the conformance kit checks the provider with. The capability declaration is empty until the use cases fill
///     it in from Moneta's App API: UC-01 registers the provider here, and the conformance suites are derived for this
///     fixture once there is a provider to check.
/// </summary>
public sealed class MonetaFixture : IBillingProviderFixture
{
    /// <summary>A sentinel Standard Webhooks secret, never a real one.</summary>
    public string WebhookSecret => "whsec_bW9uZXRhLWNvbmZvcm1hbmNlLXNlY3JldA==";

    /// <inheritdoc />
    public IBillingProviderStub Stub { get; } = new MonetaStub();

    /// <inheritdoc />
    public IWebhookSigner Signer =>
        throw new NotSupportedException("UC-11 signs webhooks the way Moneta does.");

    /// <inheritdoc />
    public ProviderCapabilities Capabilities { get; } = new()
    {
        Styles = new HashSet<CheckoutStyles>(),
        CanCancelCheckout = false,
        SubscriptionStatuses = [],
        CheckoutStatuses = [],
        WebhookTolerance = TimeSpan.Zero,
        Currencies = [],
        TakesIdempotencyKeys = false
    };

    /// <inheritdoc />
    public void Register(IServiceCollection services, Func<string, string?> read, string prefix,
        ReferenceProofOptions proofOptions) =>
        throw new NotSupportedException("UC-01 registers the provider.");

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Settings(string prefix, ConformanceCatalog catalog) =>
        throw new NotSupportedException("UC-01 maps the catalog to Moneta's ids.");
}
