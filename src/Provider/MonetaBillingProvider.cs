using ArturRios.Billing.Moneta.Client;
using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Moneta.Webhooks;
using Microsoft.Extensions.Logging;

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

    private static readonly CheckoutStyles[] s_styles = [CheckoutStyles.Hosted];

    private readonly IHttpClientFactory _clients;
    private readonly ILogger _logger;
    private readonly MonetaWebhookReader _webhooks;

    /// <summary>Creates the provider; registration does it, from the app's settings.</summary>
    /// <param name="options">The checked settings.</param>
    /// <param name="proofOptions">How references are signed and verified.</param>
    /// <param name="clients">Builds the App API client registration configured.</param>
    /// <param name="logger">Where failed calls are logged.</param>
    internal MonetaBillingProvider(MonetaOptions options, ReferenceProofOptions proofOptions,
        IHttpClientFactory clients, ILogger logger)
    {
        Options = options;
        ProofOptions = proofOptions;
        _clients = clients;
        _logger = logger;
        _webhooks = new MonetaWebhookReader(options, proofOptions);
    }

    /// <summary>The checked settings.</summary>
    internal MonetaOptions Options { get; }

    /// <summary>How references are signed and verified.</summary>
    internal ReferenceProofOptions ProofOptions { get; }

    /// <inheritdoc />
    public string Name => ProviderName;

    /// <inheritdoc />
    public async Task<BillingResult<CheckoutSession>> CreateCheckoutAsync(CheckoutRequest request,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (IdempotencyKeys.Validate(idempotencyKey) is { } keyRefused)
        {
            return BillingResult<CheckoutSession>.Rejected(keyRefused);
        }

        if (CheckoutRequestValidator.AsResult<CheckoutSession>(request, Options.Prices, Options.Coupons, s_styles) is
            { } refused)
        {
            return refused;
        }

        if (Options.SuccessUrl is null || Options.CancelUrl is null)
        {
            return BillingResult<CheckoutSession>.Rejected(BillingErrorCodes.StyleNotConfigured);
        }

        var body = new MonetaCheckoutRequest(
            Options.Prices.IdFor(request.Code, request.Cycle)!,
            request.Quantity,
            request.CouponCode is null ? null : Options.Coupons.IdFor(request.CouponCode),
            request.CustomerId,
            request.CustomerId is null ? request.CustomerEmail : null,
            request.Reference,
            ReferenceProof.Fields(request.Reference, Options.WebhookSecret, ProofOptions),
            Options.SuccessUrl.AbsoluteUri,
            Options.CancelUrl.AbsoluteUri);

        var created = await Client().SendAsync<MonetaCheckout>(
            new MonetaCall(HttpMethod.Post, "checkouts", "/checkouts", body, idempotencyKey),
            checkout => !string.IsNullOrWhiteSpace(checkout.Id) && WebAddress(checkout.Url) is not null &&
                        checkout.ExpiresAt is not null,
            cancellationToken);

        return created.Outcome == BillingOutcomes.Ok
            ? BillingResult<CheckoutSession>.Ok(CheckoutSession.Hosted(created.Value!.Id!,
                WebAddress(created.Value.Url)!, created.Value.ExpiresAt))
            : Fail<MonetaCheckout, CheckoutSession>(created);
    }

    /// <inheritdoc />
    public async Task<BillingResult<CheckoutStatus>> GetCheckoutStateAsync(string checkoutId,
        CancellationToken cancellationToken)
    {
        var read = await ReadCheckoutAsync(checkoutId, cancellationToken);

        if (read.Outcome != BillingOutcomes.Ok)
        {
            return Fail<MonetaCheckout, CheckoutStatus>(read);
        }

        return CheckoutState(read.Value!.State!) is { } state
            ? BillingResult<CheckoutStatus>.Ok(new CheckoutStatus(state, read.Value.State!))
            : Undocumented<CheckoutStatus>(CheckoutTemplate, read.Value.State!);
    }

    /// <inheritdoc />
    public async Task<BillingResult<CheckoutCancellation>> CancelCheckoutAsync(string checkoutId,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        if (IdempotencyKeys.Validate(idempotencyKey) is { } keyRefused)
        {
            return BillingResult<CheckoutCancellation>.Rejected(keyRefused);
        }

        // Step 2: Moneta cancels only an Open checkout, so the package reads it first (FR-CK-13).
        var read = await ReadCheckoutAsync(checkoutId, cancellationToken);

        if (read.Outcome != BillingOutcomes.Ok)
        {
            return Fail<MonetaCheckout, CheckoutCancellation>(read);
        }

        var checkout = read.Value!;

        switch (CheckoutState(checkout.State!))
        {
            case CheckoutStates.Expired:
                return Cancellation(CheckoutCancellationStates.AlreadyExpired);
            case CheckoutStates.Paid:
                return Cancellation(CheckoutCancellationStates.AlreadyPaid);
            case CheckoutStates.Canceled:
                return Cancellation(CheckoutCancellationStates.Canceled);
            case CheckoutStates.Processing or CheckoutStates.Failed when checkout.ExpiresAt is { } expiresAt:
                return BillingResult<CheckoutCancellation>.Ok(
                    new CheckoutCancellation(CheckoutCancellationStates.NotCancelable, expiresAt));
            case CheckoutStates.Open:
                break;
            case CheckoutStates.Processing or CheckoutStates.Failed:
                return BillingResult<CheckoutCancellation>.Unavailable();
            default:
                return Undocumented<CheckoutCancellation>(CheckoutTemplate, checkout.State!);
        }

        // Step 3 (FR-CK-14); a refusal because it left Open in between is Moneta's code (AF-07).
        var canceled = await Client().SendAsync<MonetaCheckout>(
            new MonetaCall(HttpMethod.Post, $"checkouts/{Uri.EscapeDataString(checkoutId)}/cancel",
                "/checkouts/{id}/cancel", IdempotencyKey: idempotencyKey),
            answer => !string.IsNullOrWhiteSpace(answer.Id), cancellationToken);

        return canceled.Outcome == BillingOutcomes.Ok
            ? Cancellation(CheckoutCancellationStates.Canceled)
            : Fail<MonetaCheckout, CheckoutCancellation>(canceled);

        static BillingResult<CheckoutCancellation> Cancellation(CheckoutCancellationStates state) =>
            BillingResult<CheckoutCancellation>.Ok(new CheckoutCancellation(state));
    }

    /// <inheritdoc />
    public Task<BillingResult<bool>> ChangePlanAsync(string subscriptionId, string planCode, BillingCycles cycle,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        if (IdempotencyKeys.Validate(idempotencyKey) is { } keyRefused)
        {
            return Task.FromResult(BillingResult<bool>.Rejected(keyRefused));
        }

        // FR-SU-01: only a plan's price, never a one-off product's.
        return Options.Prices.IdFor(planCode, cycle) is { } priceId
            ? WriteSubscriptionAsync(subscriptionId, "change", new MonetaSubscriptionChange(priceId, null),
                idempotencyKey, cancellationToken)
            : Task.FromResult(BillingResult<bool>.Rejected(BillingErrorCodes.UnknownPlan));
    }

    /// <inheritdoc />
    public Task<BillingResult<bool>> ChangeQuantityAsync(string subscriptionId, int quantity, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (IdempotencyKeys.Validate(idempotencyKey) is { } keyRefused)
        {
            return Task.FromResult(BillingResult<bool>.Rejected(keyRefused));
        }

        // FR-SU-03: Moneta never sees a quantity below one; a price not per seat is Moneta's to refuse (AF-04).
        return quantity < 1
            ? Task.FromResult(BillingResult<bool>.Rejected(BillingErrorCodes.QuantityInvalid))
            : WriteSubscriptionAsync(subscriptionId, "change", new MonetaSubscriptionChange(null, quantity),
                idempotencyKey, cancellationToken);
    }

    /// <inheritdoc />
    public Task<BillingResult<bool>> CancelSubscriptionAsync(string subscriptionId,
        SubscriptionCancellationTimings timing, string idempotencyKey, CancellationToken cancellationToken)
    {
        if (IdempotencyKeys.Validate(idempotencyKey) is { } keyRefused)
        {
            return Task.FromResult(BillingResult<bool>.Rejected(keyRefused));
        }

        // FR-SU-05; a timing the core does not define is never guessed into an immediate cancellation.
        var sent = timing switch
        {
            SubscriptionCancellationTimings.Immediately => "Immediately",
            SubscriptionCancellationTimings.AtPeriodEnd => "AtPeriodEnd",
            _ => null
        };

        return sent is null
            ? Task.FromResult(BillingResult<bool>.Unavailable())
            : WriteSubscriptionAsync(subscriptionId, "cancel", new MonetaSubscriptionCancel(sent), idempotencyKey,
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<BillingResult<SubscriptionCancellationStates>> GetSubscriptionStateAsync(string subscriptionId,
        CancellationToken cancellationToken)
    {
        const string template = "/subscriptions/{id}";
        var read = await Client().SendAsync<MonetaSubscription>(
            new MonetaCall(HttpMethod.Get, $"subscriptions/{Uri.EscapeDataString(subscriptionId ?? "")}", template),
            subscription => !string.IsNullOrWhiteSpace(subscription.Id) &&
                            !string.IsNullOrWhiteSpace(subscription.State), cancellationToken);

        // FR-SU-08: a subscription that cannot be read, refused (4xx) included, is never reported canceled.
        if (read.Outcome != BillingOutcomes.Ok)
        {
            return BillingResult<SubscriptionCancellationStates>.Unavailable();
        }

        return MonetaMapping.SubscriptionState(read.Value!.State) switch
        {
            SubscriptionStates.Canceled => BillingResult<SubscriptionCancellationStates>.Ok(
                SubscriptionCancellationStates.Canceled),
            null => Undocumented<SubscriptionCancellationStates>(template, read.Value.State!),
            _ => BillingResult<SubscriptionCancellationStates>.Ok(SubscriptionCancellationStates.NotCanceled)
        };
    }

    /// <inheritdoc />
    public async Task<BillingResult<Uri>> CreatePortalSessionAsync(string customerId, string? subscriptionId,
        CancellationToken cancellationToken)
    {
        // FR-PP-02: the subscription is not sent; Moneta's customer area shows every subscription of the customer.
        var link = await Client().SendAsync<MonetaSessionLink>(
            new MonetaCall(HttpMethod.Post, $"customers/{Uri.EscapeDataString(customerId ?? "")}/session-links",
                "/customers/{id}/session-links", new MonetaSessionLinkRequest(Options.ReturnUrl?.AbsoluteUri)),
            answer => WebAddress(answer.Url) is not null, cancellationToken);

        return link.Outcome == BillingOutcomes.Ok
            ? BillingResult<Uri>.Ok(WebAddress(link.Value!.Url)!)
            : Fail<MonetaSessionLink, Uri>(link);
    }

    /// <inheritdoc />
    public async Task<BillingResult<IReadOnlyList<Price>>> GetPricesAsync(CancellationToken cancellationToken)
    {
        // FR-PP-03 – FR-PP-05, FR-PP-07: a mapped price whose amounts cannot be read makes the answer unusable, which
        // the client logs with the path template and answers Unavailable.
        List<Price>? prices = null;
        var read = await Client().SendAsync<List<MonetaProduct?>>(
            new MonetaCall(HttpMethod.Get, "products", "/products"),
            products => (prices = Prices(products)) is not null, cancellationToken);

        // FR-PP-06's log of a mapped price Moneta does not list needs the core's PlanMap to list its ids, which
        // ArturRios.Billing 0.3.0 cannot; such a price is left out.
        return read.Outcome == BillingOutcomes.Ok
            ? BillingResult<IReadOnlyList<Price>>.Ok(prices!)
            : Fail<List<MonetaProduct?>, IReadOnlyList<Price>>(read);
    }

    /// <summary>A <see cref="Price" /> for each listed price the map holds; null when one's amounts cannot be read.</summary>
    private List<Price>? Prices(List<MonetaProduct?> products)
    {
        var prices = new List<Price>();

        foreach (var price in products.SelectMany(product => product?.Prices ?? []))
        {
            if (price?.Id is not { } id || Options.Prices.Find(id) is not { } entry)
            {
                continue;
            }

            if (Amounts(price.Amounts) is not { } amounts)
            {
                return null;
            }

            prices.Add(new Price(entry.Code, entry.Cycle, amounts));
        }

        return prices;
    }

    /// <summary>At least one amount, each zero or more in a currency of three letters, no currency twice; or null.</summary>
    private static List<PriceAmount>? Amounts(IReadOnlyList<MonetaAmount?>? listed)
    {
        if (listed is not { Count: > 0 })
        {
            return null;
        }

        var amounts = new List<PriceAmount>();
        var currencies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var amount in listed)
        {
            if (amount is not { Amount: >= 0, Currency: { Length: 3 } currency } ||
                !currency.All(char.IsAsciiLetter) || !currencies.Add(currency))
            {
                return null;
            }

            amounts.Add(new PriceAmount(amount.Amount.Value, currency));
        }

        return amounts;
    }

    /// <inheritdoc />
    public WebhookReading ReadWebhook(IReadOnlyDictionary<string, string> headers, string body, DateTimeOffset now) =>
        _webhooks.Read(headers, body, now);

    private const string CheckoutTemplate = "/checkouts/{id}";

    /// <summary>Moneta's checkout states, one to one (FR-CK-11); null for one Moneta does not document.</summary>
    private static CheckoutStates? CheckoutState(string state) => state switch
    {
        "Open" => CheckoutStates.Open,
        "Processing" => CheckoutStates.Processing,
        "Paid" => CheckoutStates.Paid,
        "Failed" => CheckoutStates.Failed,
        "Expired" => CheckoutStates.Expired,
        "Canceled" => CheckoutStates.Canceled,
        _ => null
    };

    /// <summary><c>GET /checkouts/{id}</c>: a checkout with its id and state.</summary>
    private Task<BillingResult<MonetaCheckout>> ReadCheckoutAsync(string checkoutId,
        CancellationToken cancellationToken) =>
        Client().SendAsync<MonetaCheckout>(
            new MonetaCall(HttpMethod.Get, $"checkouts/{Uri.EscapeDataString(checkoutId ?? "")}", CheckoutTemplate),
            checkout => !string.IsNullOrWhiteSpace(checkout.Id) && checkout.State is not null, cancellationToken);

    /// <summary>
    ///     <c>POST /subscriptions/{id}/{action}</c> under the app's key: Ok <c>true</c> whether Moneta applies the change
    ///     at once or schedules it (FR-SU-02, FR-SU-04, FR-SU-05).
    /// </summary>
    private async Task<BillingResult<bool>> WriteSubscriptionAsync(string subscriptionId, string action, object body,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        var written = await Client().SendAsync<MonetaSubscription>(
            new MonetaCall(HttpMethod.Post, $"subscriptions/{Uri.EscapeDataString(subscriptionId ?? "")}/{action}",
                $"/subscriptions/{{id}}/{action}", body, idempotencyKey),
            subscription => !string.IsNullOrWhiteSpace(subscription.Id), cancellationToken);

        return written.Outcome == BillingOutcomes.Ok
            ? BillingResult<bool>.Ok(true)
            : Fail<MonetaSubscription, bool>(written);
    }

    /// <summary>A state Moneta does not document: logged with the path template, and Unavailable (FR-CK-12).</summary>
    private BillingResult<T> Undocumented<T>(string template, string state)
    {
        _logger.LogWarning("Moneta {Path} answered the undocumented state {State}", template, state);

        return BillingResult<T>.Unavailable();
    }

    /// <summary>An absolute <c>http</c> or <c>https</c> address, or null.</summary>
    private static Uri? WebAddress(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var address) &&
        (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
            ? address
            : null;

    private MonetaClient Client() =>
        new(_clients.CreateClient(MonetaBillingRegistration.HttpClientName), _logger);

    private static BillingResult<TOut> Fail<TIn, TOut>(BillingResult<TIn> failed) =>
        failed.Outcome == BillingOutcomes.Rejected
            ? BillingResult<TOut>.Rejected(failed.ErrorCode)
            : BillingResult<TOut>.Unavailable();

    // Each operation comes with its use case (UC-02 to UC-11); until then it answers as Moneta unreachable would.
    private static Task<BillingResult<T>> NotYet<T>() => Task.FromResult(BillingResult<T>.Unavailable());
}
