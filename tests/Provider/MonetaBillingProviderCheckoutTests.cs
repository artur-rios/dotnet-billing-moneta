using System.Net;
using System.Text.Json;
using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-02: the app opens a checkout on Moneta's hosted page (FR-CK-01 – FR-CK-10, FR-HT-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderCheckoutTests
{
    private const string Key = "checkout-key-1";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static CheckoutRequest Plan(string? customerId = null, string? email = null, string? coupon = null,
        int quantity = 3, bool allowCoupons = false, CheckoutStyles style = CheckoutStyles.Hosted,
        string planCode = "pro", string reference = "order-1") =>
        CheckoutRequest.ForSubscription(planCode, BillingCycles.Yearly, reference, style, quantity, customerId,
            email, coupon, allowCoupons);

    private static MonetaTestProvider Answering(object? checkout = null)
    {
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, HttpStatusCode.Created,
            MonetaPayloads.Ok(checkout ?? MonetaPayloads.Checkout()));

        return test;
    }

    private static JsonElement Body(MonetaTestProvider test) =>
        JsonDocument.Parse(Assert.Single(test.Handler.Requests).Body!).RootElement;

    private static bool Has(JsonElement body, string name) => body.TryGetProperty(name, out _);

    [Fact]
    public async Task GivenAPlanCheckout_WhenTheAppStartsIt_ThenMonetaOpensItAndTheAppGetsItsHostedPage()
    {
        // Given
        var test = Answering();

        // When
        var result = await test.Provider.CreateCheckoutAsync(Plan(coupon: "launch"), Key, Token);

        // Then (steps 5 to 7)
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal((MonetaPayloads.CheckoutId, CheckoutStyles.Hosted, MonetaPayloads.ExpiresAt, null),
            (result.Value!.Id, result.Value.Style, result.Value.ExpiresAt, result.Value.ClientSecret));
        Assert.Equal(new Uri($"https://moneta.example.com/checkout/{MonetaPayloads.CheckoutId}"), result.Value.Url);

        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Post, CheckoutsPath), (request.Method, request.Path));
        Assert.Equal(Key, request.Headers["Idempotency-Key"]);
        Assert.Equal($"Bearer {ApiKey}", request.Headers["Authorization"]);

        var body = Body(test);
        Assert.Equal(ProYearly, body.GetProperty("priceId").GetString());
        Assert.Equal(3, body.GetProperty("quantity").GetInt32());
        Assert.Equal("LAUNCH10", body.GetProperty("couponCode").GetString());
        Assert.Equal("https://app.example.com/billing/done", body.GetProperty("successUrl").GetString());
        Assert.Equal("https://app.example.com/billing", body.GetProperty("cancelUrl").GetString());
        Assert.False(Has(body, "expiresAt"));
    }

    [Fact]
    public async Task GivenAReference_WhenTheCheckoutIsSent_ThenItAndItsProofRideInTheMetadata()
    {
        // Given (FR-CK-07)
        var test = Answering();

        // When
        await test.Provider.CreateCheckoutAsync(Plan(reference: "order-77"), Key, Token);

        // Then
        var body = Body(test);
        var metadata = body.GetProperty("metadata");
        Assert.Equal("order-77", body.GetProperty("reference").GetString());
        Assert.Equal("order-77", metadata.GetProperty(ReferenceProofOptions.DefaultReferenceField).GetString());
        Assert.True(ReferenceProof.Verifies("order-77",
            metadata.GetProperty(ReferenceProofOptions.DefaultProofField).GetString(), Secret));
    }

    [Fact]
    public async Task GivenTheAppsProofFields_WhenTheCheckoutIsSent_ThenTheMetadataUsesThem()
    {
        // Given (FR-RG-12)
        var proof = new ReferenceProofOptions { ReferenceField = "app_ref", ProofField = "app_ref_proof" };
        var test = Create(options: new MonetaRegistrationOptions { ProofOptions = proof });
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, HttpStatusCode.Created,
            MonetaPayloads.Ok(MonetaPayloads.Checkout()));

        // When
        await test.Provider.CreateCheckoutAsync(Plan(), Key, Token);

        // Then
        var metadata = Body(test).GetProperty("metadata");
        Assert.True(ReferenceProof.Verifies("order-1", metadata.GetProperty("app_ref_proof").GetString(), Secret,
            proof));
        Assert.Equal("order-1", metadata.GetProperty("app_ref").GetString());
    }

    [Fact]
    public async Task GivenAOneOffProduct_WhenTheAppStartsItsCheckout_ThenTheProductsPriceIsSent()
    {
        // Given
        var test = Answering();

        // When
        var result = await test.Provider.CreateCheckoutAsync(
            CheckoutRequest.ForPurchase("ebook", "order-2", CheckoutStyles.Hosted), Key, Token);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        var body = Body(test);
        Assert.Equal(Ebook, body.GetProperty("priceId").GetString());
        Assert.Equal(1, body.GetProperty("quantity").GetInt32());
        Assert.False(Has(body, "couponCode"));
    }

    [Theory]
    [InlineData("", BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData(null, BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData("x256", BillingErrorCodes.IdempotencyKeyTooLong)]
    public async Task GivenABadIdempotencyKey_WhenTheAppStartsACheckout_ThenItIsRefusedAndMonetaIsNotCalled(
        string? key, string code)
    {
        // Given (AF-01)
        var test = Answering();

        // When
        var result = await test.Provider.CreateCheckoutAsync(Plan(), key == "x256" ? new string('k', 256) : key!,
            Token);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, code), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenAKeyOf255Characters_WhenTheAppStartsACheckout_ThenItIsSentUnchanged()
    {
        // Given
        var test = Answering();
        var key = new string('k', 255);

        // When
        await test.Provider.CreateCheckoutAsync(Plan(), key, Token);

        // Then
        Assert.Equal(key, Assert.Single(test.Handler.Requests).Headers["Idempotency-Key"]);
    }

    public static TheoryData<CheckoutRequest, string> Refusals => new()
    {
        // AF-02
        { Plan(reference: ""), BillingErrorCodes.ReferenceMissing },
        { Plan(reference: new string('r', 201)), BillingErrorCodes.ReferenceTooLong },
        { Plan(quantity: 0), BillingErrorCodes.QuantityInvalid },
        { Plan(email: "not-an-email"), BillingErrorCodes.EmailInvalid },
        // AF-03
        { Plan(style: CheckoutStyles.Embedded), BillingErrorCodes.StyleNotSupported },
        // AF-04
        { Plan(planCode: "team"), BillingErrorCodes.UnknownPlan },
        { CheckoutRequest.ForPurchase("course", "order-3", CheckoutStyles.Hosted), BillingErrorCodes.UnknownProduct },
        // AF-05
        { Plan(coupon: "spring"), BillingErrorCodes.UnknownCoupon }
    };

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task GivenARequestTheLibraryRefuses_WhenTheAppStartsACheckout_ThenMonetaIsNotCalled(
        CheckoutRequest request, string code)
    {
        // Given
        var test = Answering();

        // When
        var result = await test.Provider.CreateCheckoutAsync(request, Key, Token);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, code), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Theory]
    [InlineData("APP_MONETA_SUCCESS_URL")]
    [InlineData("APP_MONETA_CANCEL_URL")]
    public async Task GivenAReturnAddressNotSet_WhenTheAppStartsACheckout_ThenTheStyleIsNotConfigured(string name)
    {
        // Given (AF-06)
        var settings = Settings();
        settings.Remove(name);
        var test = Create(settings);

        // When
        var result = await test.Provider.CreateCheckoutAsync(Plan(), Key, Token);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, BillingErrorCodes.StyleNotConfigured),
            (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenACustomerIdAndAnEmail_WhenTheCheckoutIsSent_ThenOnlyTheCustomerIdIsSent()
    {
        // Given (AF-07)
        var test = Answering();

        // When
        await test.Provider.CreateCheckoutAsync(Plan(MonetaPayloads.CustomerId, "ada@example.com"), Key, Token);

        // Then
        var body = Body(test);
        Assert.Equal(MonetaPayloads.CustomerId, body.GetProperty("customerId").GetString());
        Assert.False(Has(body, "email"));
    }

    [Fact]
    public async Task GivenOnlyAnEmail_WhenTheCheckoutIsSent_ThenTheEmailIsSent()
    {
        // Given (AF-08)
        var test = Answering();

        // When
        await test.Provider.CreateCheckoutAsync(Plan(email: "ada@example.com"), Key, Token);

        // Then
        var body = Body(test);
        Assert.Equal("ada@example.com", body.GetProperty("email").GetString());
        Assert.False(Has(body, "customerId"));
    }

    [Fact]
    public async Task GivenNeitherCustomerNorEmail_WhenTheCheckoutIsSent_ThenNeitherIsSent()
    {
        // Given
        var test = Answering();

        // When
        await test.Provider.CreateCheckoutAsync(Plan(), Key, Token);

        // Then
        var body = Body(test);
        Assert.False(Has(body, "customerId"));
        Assert.False(Has(body, "email"));
    }

    [Fact]
    public async Task GivenCustomerCouponsAllowed_WhenTheCheckoutIsSent_ThenNothingMoreIsSent()
    {
        // Given (AF-09)
        var test = Answering();

        // When
        var result = await test.Provider.CreateCheckoutAsync(Plan(allowCoupons: true), Key, Token);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal(
            ["cancelUrl", "metadata", "priceId", "quantity", "reference", "successUrl"],
            Body(test).EnumerateObject().Select(property => property.Name).Order());
    }
}
