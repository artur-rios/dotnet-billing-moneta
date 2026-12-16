namespace ArturRios.Billing.Moneta.Client;

/// <summary>The Subscription object's fields the package reads (moneta-docs §5.11).</summary>
internal sealed record MonetaSubscription
{
    public string? Id { get; init; }
    public string? CustomerId { get; init; }
    public string? PriceId { get; init; }
    public int? Quantity { get; init; }
    public string? State { get; init; }
    public DateTimeOffset? CurrentPeriodEnd { get; init; }
    public DateTimeOffset? TrialEnd { get; init; }
    public bool CancelAtPeriodEnd { get; init; }
    public IReadOnlyDictionary<string, string>? Metadata { get; init; }

    /// <summary>Whether it carries what a neutral subscription needs: an id, a state and a quantity of at least one.</summary>
    public bool Usable => !string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(State) && Quantity >= 1;
}

/// <summary>The body of <c>POST /subscriptions/{id}/change</c>: a price, a quantity, or both; null is not sent.</summary>
internal sealed record MonetaSubscriptionChange(string? PriceId, int? Quantity);

/// <summary>The body of <c>POST /subscriptions/{id}/cancel</c>: <c>Immediately</c> or <c>AtPeriodEnd</c>.</summary>
internal sealed record MonetaSubscriptionCancel(string Timing);
