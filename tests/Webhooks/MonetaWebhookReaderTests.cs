using System.Text.Json;
using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Webhooks;

/// <summary>UC-11: the app passes Moneta's request to the package, which authenticates and reads it.</summary>
[Trait("Category", "Unit")]
public sealed class MonetaWebhookReaderTests
{
    private const string EventId = "e7f0a1b2-0000-4000-8000-0000000000e1";

    private static readonly DateTimeOffset s_now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly MonetaSigner s_signer = new(Secret);

    private static Dictionary<string, object?> Subscription(string state = "Active", string? priceId = ProYearly,
        bool cancelAtPeriodEnd = false, Dictionary<string, string>? metadata = null) => new()
        {
            ["id"] = MonetaPayloads.SubscriptionId,
            ["customerId"] = MonetaPayloads.CustomerId,
            ["priceId"] = priceId,
            ["quantity"] = 4,
            ["couponCode"] = null,
            ["currency"] = "BRL",
            ["state"] = state,
            ["givesAccess"] = true,
            ["currentPeriodStart"] = "2026-12-01T12:00:00Z",
            ["currentPeriodEnd"] = "2027-12-01T12:00:00Z",
            ["trialEnd"] = state == "Trialing" ? "2026-12-15T12:00:00Z" : null,
            ["cancelAtPeriodEnd"] = cancelAtPeriodEnd,
            ["canceledAt"] = null,
            ["suspendedAt"] = null,
            ["scheduledPriceId"] = null,
            ["scheduledQuantity"] = null,
            ["metadata"] = metadata ?? Proven("order-1")
        };

    private static Dictionary<string, string> Proven(string reference, ReferenceProofOptions? options = null) =>
        new(ReferenceProof.Fields(reference, Secret, options));

    private static string Event(string type, object data) => JsonSerializer.Serialize(new
    {
        id = EventId,
        type,
        createdAt = "2026-12-16T11:59:00Z",
        data
    });

    private static WebhookReading Read(string body, IReadOnlyDictionary<string, string>? headers = null,
        DateTimeOffset? now = null, MonetaTestProvider? test = null) =>
        (test ?? Create()).Provider.ReadWebhook(headers ?? s_signer.Sign(body, s_now), body, now ?? s_now);

    private static BillingProviderEvent EventOf(WebhookReading reading) =>
        Assert.IsType<WebhookReading.Event>(reading).BillingEvent;

    [Fact]
    public void GivenASignedSubscriptionEvent_WhenTheAppReadsIt_ThenItGetsTheSubscription()
    {
        // Given
        var body = Event("subscription.updated", Subscription(cancelAtPeriodEnd: true));

        // When
        var billingEvent = EventOf(Read(body));

        // Then (steps 2 to 7)
        Assert.Equal((EventId, "subscription.updated", new DateTimeOffset(2026, 12, 16, 11, 59, 0, TimeSpan.Zero)),
            (billingEvent.EventId, billingEvent.EventType, billingEvent.OccurredAt));
        Assert.Null(billingEvent.Purchase);
        var subscription = billingEvent.Subscription!;
        Assert.Equal((MonetaPayloads.SubscriptionId, MonetaPayloads.CustomerId, SubscriptionStates.Active, "Active"),
            (subscription.Id, subscription.CustomerId, subscription.State, subscription.RawStatus));
        Assert.Equal(("pro", BillingCycles.Yearly, 4), (subscription.PlanCode, subscription.Cycle,
            subscription.Quantity));
        var periodEnd = new DateTimeOffset(2027, 12, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal((periodEnd, true, periodEnd, null),
            (subscription.PeriodEndsAt, subscription.CancelsAtPeriodEnd, subscription.CancelsAt,
                subscription.TrialEndsAt));
        Assert.Equal("order-1", subscription.Reference);
    }

    [Theory]
    [InlineData("Trialing", SubscriptionStates.Trialing)]
    [InlineData("Active", SubscriptionStates.Active)]
    [InlineData("PastDue", SubscriptionStates.PastDue)]
    [InlineData("Suspended", SubscriptionStates.Unpaid)]
    [InlineData("Canceled", SubscriptionStates.Canceled)]
    [InlineData("Paused", SubscriptionStates.Unknown)]
    public void GivenEachState_WhenTheSubscriptionIsRead_ThenItIsMappedAndKeptRaw(string state,
        SubscriptionStates expected)
    {
        // Given (AF-07, AF-08, FR-SU-09)
        var body = Event("subscription.updated", Subscription(state));

        // When
        var subscription = EventOf(Read(body)).Subscription!;

        // Then
        Assert.Equal((expected, state), (subscription.State, subscription.RawStatus));
    }

    [Fact]
    public void GivenATrial_WhenTheSubscriptionIsRead_ThenItsEndIsReported()
    {
        // Given (FR-SU-11)
        var body = Event("subscription.created", Subscription("Trialing"));

        // When
        var subscription = EventOf(Read(body)).Subscription!;

        // Then
        Assert.Equal(new DateTimeOffset(2026, 12, 15, 12, 0, 0, TimeSpan.Zero), subscription.TrialEndsAt);
        Assert.False(subscription.CancelsAtPeriodEnd);
        Assert.Null(subscription.CancelsAt);
    }

    [Theory]
    [InlineData("9f9f9f9f-0000-4000-8000-000000000009")]
    [InlineData(Ebook)]
    [InlineData(null)]
    public void GivenAPriceNotMappedToAPlan_WhenTheSubscriptionIsRead_ThenItHasNoPlanCodeOrCycle(string? priceId)
    {
        // Given (AF-06)
        var body = Event("subscription.updated", Subscription(priceId: priceId));

        // When
        var subscription = EventOf(Read(body)).Subscription!;

        // Then
        Assert.Equal((null, null), (subscription.PlanCode, subscription.Cycle));
    }

    public static TheoryData<Dictionary<string, string>> UnprovenMetadata => new()
    {
        new Dictionary<string, string>(),
        new Dictionary<string, string> { [ReferenceProofOptions.DefaultReferenceField] = "order-1" },
        new Dictionary<string, string>
        {
            [ReferenceProofOptions.DefaultReferenceField] = "order-1",
            [ReferenceProofOptions.DefaultProofField] = Proven("order-2")[ReferenceProofOptions.DefaultProofField]
        }
    };

    [Theory]
    [MemberData(nameof(UnprovenMetadata))]
    public void GivenNoProofOrOneThatDoesNotVerify_WhenTheSubscriptionIsRead_ThenItHasNoReference(
        Dictionary<string, string> metadata)
    {
        // Given (AF-05, FR-SU-15)
        var body = Event("subscription.updated", Subscription(metadata: metadata));

        // When
        var subscription = EventOf(Read(body)).Subscription!;

        // Then
        Assert.Null(subscription.Reference);
    }

    [Fact]
    public void GivenTheAppsProofFields_WhenTheSubscriptionIsRead_ThenTheReferenceIsReadFromThem()
    {
        // Given
        var proof = new ReferenceProofOptions { ReferenceField = "app_ref", ProofField = "app_ref_proof" };
        var test = Create(options: new MonetaRegistrationOptions { ProofOptions = proof });
        var body = Event("subscription.updated", Subscription(metadata: Proven("order-9", proof)));

        // When
        var subscription = EventOf(Read(body, test: test)).Subscription!;

        // Then
        Assert.Equal("order-9", subscription.Reference);
    }

    [Fact]
    public void GivenAOneOffCheckoutPaid_WhenTheAppReadsIt_ThenItGetsThePurchase()
    {
        // Given (AF-03, FR-WH-11, FR-WH-13)
        var checkout = MonetaPayloads.Checkout("Paid", priceId: Ebook);
        checkout["customerId"] = MonetaPayloads.CustomerId;
        checkout["quantity"] = 2;
        checkout["currency"] = "BRL";
        checkout["total"] = 9_980L;
        checkout["metadata"] = Proven("order-5");
        var body = Event("checkout.paid", checkout);

        // When
        var billingEvent = EventOf(Read(body));

        // Then
        Assert.Null(billingEvent.Subscription);
        var purchase = billingEvent.Purchase!;
        Assert.Equal((MonetaPayloads.CheckoutId, MonetaPayloads.CustomerId, "ebook", 2, 9_980L, "BRL", "order-5"),
            (purchase.Id, purchase.CustomerId, purchase.ProductCode, purchase.Quantity, purchase.Amount,
                purchase.CurrencyCode, purchase.Reference));
    }

    [Fact]
    public void GivenAOneOffCheckoutPaidWithoutAVerifiedProof_WhenTheAppReadsIt_ThenThePurchaseHasNoReference()
    {
        // Given (AF-05)
        var checkout = MonetaPayloads.Checkout("Paid", priceId: Ebook);
        checkout["currency"] = "BRL";
        checkout["total"] = 4_990L;
        checkout["metadata"] = new Dictionary<string, string> { [ReferenceProofOptions.DefaultReferenceField] = "x" };

        // When
        var purchase = EventOf(Read(Event("checkout.paid", checkout))).Purchase!;

        // Then
        Assert.Null(purchase.Reference);
    }

    [Theory]
    [InlineData("checkout.paid", true)]
    [InlineData("checkout.expired", false)]
    [InlineData("bill.paid", false)]
    [InlineData("payment.failed", false)]
    [InlineData("refund.succeeded", false)]
    [InlineData("dispute.opened", false)]
    [InlineData("invoice.issued", false)]
    [InlineData("customer.deleted", false)]
    public void GivenAnyOtherEvent_WhenTheAppReadsIt_ThenItHasNeitherSubscriptionNorPurchase(string type,
        bool planCheckout)
    {
        // Given (AF-04, FR-WH-12)
        var data = planCheckout
            ? MonetaPayloads.Checkout("Paid", subscriptionId: MonetaPayloads.SubscriptionId)
            : (object)new Dictionary<string, object?> { ["id"] = "x" };

        // When
        var billingEvent = EventOf(Read(Event(type, data)));

        // Then
        Assert.Equal(type, billingEvent.EventType);
        Assert.Null(billingEvent.Subscription);
        Assert.Null(billingEvent.Purchase);
    }

    public static TheoryData<string> UnreadableBodies => new()
    {
        "not json",
        "[]",
        JsonSerializer.Serialize(new { type = "subscription.updated", createdAt = "2026-12-16T11:59:00Z", data = new { } }),
        JsonSerializer.Serialize(new { id = EventId, createdAt = "2026-12-16T11:59:00Z", data = new { } }),
        JsonSerializer.Serialize(new { id = EventId, type = "bill.paid", data = new { } }),
        JsonSerializer.Serialize(new { id = EventId, type = "bill.paid", createdAt = "yesterday", data = new { } }),
        JsonSerializer.Serialize(new { id = EventId, type = "bill.paid", createdAt = "2026-12-16T11:59:00Z" }),
        JsonSerializer.Serialize(new { id = EventId, type = "bill.paid", createdAt = "2026-12-16T11:59:00Z", data = 3 }),
        // A subscription with no state or quantity, and a one-off purchase with no amount.
        JsonSerializer.Serialize(new
            { id = EventId, type = "subscription.updated", createdAt = "2026-12-16T11:59:00Z", data = new { id = "s" } }),
        JsonSerializer.Serialize(new
        {
            id = EventId, type = "checkout.paid", createdAt = "2026-12-16T11:59:00Z",
            data = new { id = "c", quantity = 1, subscriptionId = (string?)null }
        })
    };

    [Theory]
    [MemberData(nameof(UnreadableBodies))]
    public void GivenAnAuthenticBodyThePackageCannotRead_WhenTheAppReadsIt_ThenItIsUnreadable(string body)
    {
        // When (AF-02, FR-WH-08)
        var reading = Read(body);

        // Then
        Assert.IsType<WebhookReading.Unreadable>(reading);
    }

    [Fact]
    public void GivenAnUnsignedBody_WhenTheAppReadsIt_ThenItIsInvalidBeforeTheBodyIsRead()
    {
        // When (AF-01)
        var reading = Read("not json", new Dictionary<string, string>());

        // Then
        Assert.IsType<WebhookReading.Invalid>(reading);
    }
}
