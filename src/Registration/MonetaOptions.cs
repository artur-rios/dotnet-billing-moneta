namespace ArturRios.Billing.Moneta.Registration;

/// <summary>
///     The package's validated settings: Moneta's address, the integration's credentials, the price and coupon maps, and
///     the addresses Moneta sends the customer back to.
/// </summary>
/// <remarks>
///     <see cref="MonetaBillingRegistration.AddMonetaBilling(Microsoft.Extensions.DependencyInjection.IServiceCollection, Func{string, string?}, string, MonetaRegistrationOptions?)" />
///     builds it from the app's settings; an app may also build it and pass it to the other overload, which checks it by
///     the same rules. The API key and the webhook secret are never logged nor put in a message.
/// </remarks>
public sealed record MonetaOptions
{
    /// <summary>
    ///     Moneta's address in the environment the app uses: <c>https</c>, or <c>http</c> on localhost, with no query or
    ///     fragment. Every request goes to <c>{BaseUrl}/api/v1/…</c>.
    /// </summary>
    public required Uri BaseUrl { get; init; }

    /// <summary>The integration's API key, sent as <c>Authorization: Bearer</c> on every request.</summary>
    public required string ApiKey { get; init; }

    /// <summary>
    ///     The integration's webhook signing secret: <c>whsec_</c> followed by base64, the Standard Webhooks form. It also
    ///     keys the reference's proof.
    /// </summary>
    public required string WebhookSecret { get; init; }

    /// <summary>Each plan code and cycle, and each one-off product code, to its Moneta price id.</summary>
    public required PlanMap Prices { get; init; }

    /// <summary>The app's coupon codes to Moneta's coupon codes; empty when the app sells with none.</summary>
    public CouponMap Coupons { get; init; } = CouponMap.Empty;

    /// <summary>Where Moneta's checkout sends the customer after paying; a checkout needs it.</summary>
    public Uri? SuccessUrl { get; init; }

    /// <summary>Where Moneta's checkout sends a customer who leaves it; a checkout needs it.</summary>
    public Uri? CancelUrl { get; init; }

    /// <summary>Where Moneta's customer area links back to; without it, the customer area has no way back.</summary>
    public Uri? ReturnUrl { get; init; }
}
