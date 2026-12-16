using ArturRios.Billing.Moneta.Registration;

namespace ArturRios.Billing.Moneta.Provider;

/// <summary>
///     Moneta behind <see cref="IBillingProvider" />: checkouts on Moneta's hosted page, subscriptions, the customer area
///     and Moneta's signed webhooks, over Moneta's App API.
/// </summary>
/// <remarks>
///     A call never throws for anything Moneta or the network does: it answers Rejected or Unavailable. Only the caller's
///     own cancellation token ends a call with <see cref="OperationCanceledException" />.
/// </remarks>
public sealed class MonetaBillingProvider : IBillingProvider
{
    /// <summary>The provider's name, <c>moneta</c>.</summary>
    public const string ProviderName = "moneta";

    /// <summary>Creates the provider; registration does it, from the app's settings.</summary>
    /// <param name="options">The checked settings.</param>
    /// <param name="proofOptions">How references are signed and verified.</param>
    internal MonetaBillingProvider(MonetaOptions options, ReferenceProofOptions proofOptions)
    {
        Options = options;
        ProofOptions = proofOptions;
    }

    /// <summary>The checked settings.</summary>
    internal MonetaOptions Options { get; }

    /// <summary>How references are signed and verified.</summary>
    internal ReferenceProofOptions ProofOptions { get; }

    /// <inheritdoc />
    public string Name => ProviderName;

    /// <inheritdoc />
    public Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request, string idempotencyKey,
        CancellationToken cancellationToken) => NotYet<CheckoutSession>();

    /// <inheritdoc />
    public Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken) => NotYet<CheckoutStatus>();

    /// <inheritdoc />
    public Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId, string idempotencyKey,
        CancellationToken cancellationToken) => NotYet<CheckoutCancellation>();

    /// <inheritdoc />
    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken) => NotYet<bool>();

    /// <inheritdoc />
    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken) => NotYet<bool>();

    /// <inheritdoc />
    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken) =>
        NotYet<bool>();

    /// <inheritdoc />
    public Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken) => NotYet<SubscriptionCancellationStates>();

    /// <inheritdoc />
    public Task<BillingResult<Uri>> CreatePortalSessionAsync(string customerId, string? subscriptionId,
        CancellationToken cancellationToken) => NotYet<Uri>();

    /// <inheritdoc />
    public Task<BillingResult<IReadOnlyList<Price>>> GetPricesAsync(CancellationToken cancellationToken) =>
        NotYet<IReadOnlyList<Price>>();

    /// <inheritdoc />
    public WebhookReading ReadWebhook(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now) =>
        WebhookReading.Invalid.Instance;

    // Each operation comes with its use case (UC-02 to UC-11); until then it answers as Moneta unreachable would.
    private static Task<BillingResult<T>> NotYet<T>() => Task.FromResult(BillingResult<T>.Unavailable());
}
