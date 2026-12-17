using ArturRios.Billing.Moneta.Client;

namespace ArturRios.Billing.Moneta.Webhooks;

/// <summary>Moneta's subscriptions and checkouts in neutral terms (FR-SU-09 – FR-SU-15, FR-WH-11, FR-WH-13).</summary>
internal static class MonetaMapping
{
    /// <summary>Moneta's subscription states; null for one it does not document.</summary>
    public static SubscriptionStates? SubscriptionState(string? state) => state switch
    {
        "Trialing" => SubscriptionStates.Trialing,
        "Active" => SubscriptionStates.Active,
        "PastDue" => SubscriptionStates.PastDue,
        "Suspended" => SubscriptionStates.Unpaid,
        "Canceled" => SubscriptionStates.Canceled,
        _ => null
    };

    /// <summary>A usable Moneta subscription as the neutral one.</summary>
    public static ProviderSubscription Subscription(MonetaSubscription subscription, PlanMap prices, string secret,
        ReferenceProofOptions proofOptions)
    {
        var plan = subscription.PriceId is null ? null : prices.Find(subscription.PriceId);
        var isPlan = plan?.Cycle is not null;

        return new ProviderSubscription
        {
            Id = subscription.Id!,
            CustomerId = subscription.CustomerId,
            State = SubscriptionState(subscription.State) ?? SubscriptionStates.Unknown,
            RawStatus = subscription.State!,
            PlanCode = isPlan ? plan!.Code : null,
            Cycle = isPlan ? plan!.Cycle : null,
            Quantity = subscription.Quantity!.Value,
            TrialEndsAt = subscription.TrialEnd,
            PeriodEndsAt = subscription.CurrentPeriodEnd,
            CancelsAtPeriodEnd = subscription.CancelAtPeriodEnd,
            CancelsAt = subscription.CancelAtPeriodEnd ? subscription.CurrentPeriodEnd : null,
            Reference = ReferenceProof.ReadVerified(subscription.Metadata, secret, proofOptions)
        };
    }
}
