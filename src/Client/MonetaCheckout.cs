namespace ArturRios.Billing.Moneta.Client;

/// <summary>The Checkout object's fields the package reads (moneta-docs §5.11).</summary>
internal sealed record MonetaCheckout
{
    public string? Id { get; init; }
    public string? Url { get; init; }
    public string? State { get; init; }
    public string? PriceId { get; init; }
    public int? Quantity { get; init; }
    public string? CustomerId { get; init; }
    public string? Currency { get; init; }
    public long? Total { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    public string? SubscriptionId { get; init; }
    public IReadOnlyDictionary<string, string>? Metadata { get; init; }
}

/// <summary>The body of <c>POST /checkouts</c>; a field left null is not sent.</summary>
internal sealed record MonetaCheckoutRequest(
    string PriceId,
    int Quantity,
    string? CouponCode,
    string? CustomerId,
    string? Email,
    string Reference,
    IReadOnlyDictionary<string, string> Metadata,
    string SuccessUrl,
    string CancelUrl);
