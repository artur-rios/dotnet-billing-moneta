using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;
using static ArturRios.Billing.Moneta.Tests.Support.SubscriptionTestSupport;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-06: the app changes a subscription's seats (FR-SU-03, FR-SU-04, FR-HT-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderQuantityChangeTests
{
    private const string Key = "seats-key-1";

    private static Task<BillingResult<bool>> ChangeAsync(MonetaTestProvider test, int quantity = 5,
        string key = Key) =>
        test.Provider.ChangeQuantityAsync(MonetaPayloads.SubscriptionId, quantity, key, Token);

    [Theory]
    [InlineData(5)]
    [InlineData(1)]
    public async Task GivenAQuantity_WhenTheAppChangesTheSeats_ThenMonetaGetsItUnderTheKey(int quantity)
    {
        // Given (AF-03: a lower quantity is scheduled by Moneta, and still Ok)
        var test = Answering(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test, quantity);

        // Then
        Assert.Equal((BillingOutcomes.Ok, true), (result.Outcome, result.Value));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((ChangePath, Key), (request.Path, request.Headers["Idempotency-Key"]));
        var body = Body(test);
        Assert.Equal(quantity, body.GetProperty("quantity").GetInt32());
        Assert.False(body.TryGetProperty("priceId", out _));
    }

    [Fact]
    public async Task GivenAnIncreaseWaitingForItsPayment_WhenMonetaAnswers202_ThenItIsOk()
    {
        // Given: Moneta applies it once the charge is confirmed, and says so with 202
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, ChangePath, HttpStatusCode.Accepted,
            MonetaPayloads.Ok(MonetaPayloads.Subscription("Active")));

        // When
        var result = await ChangeAsync(test, 9);

        // Then
        Assert.Equal((BillingOutcomes.Ok, true), (result.Outcome, result.Value));
    }

    [Theory]
    [InlineData("", BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData("x256", BillingErrorCodes.IdempotencyKeyTooLong)]
    public async Task GivenABadKey_WhenTheAppChangesTheSeats_ThenItIsRefusedAndMonetaIsNotCalled(string key,
        string code)
    {
        // Given (AF-01)
        var test = Answering(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test, key: key == "x256" ? new string('k', 256) : key);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, code), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task GivenAQuantityBelowOne_WhenTheAppChangesTheSeats_ThenItIsInvalidAndMonetaIsNotCalled(
        int quantity)
    {
        // Given (AF-02)
        var test = Answering(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test, quantity);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, BillingErrorCodes.QuantityInvalid),
            (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenAPriceNotPerSeat_WhenMonetaRefuses_ThenItIsRejectedWithItsCode()
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, ChangePath, HttpStatusCode.UnprocessableEntity,
            MonetaPayloads.Refused("moneta.price_not_per_seat"));

        // When
        var result = await ChangeAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.price_not_per_seat"), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenMonetaFailing_WhenTheAppChangesTheSeats_ThenItIsUnavailable()
    {
        // Given (AF-05)
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, ChangePath, HttpStatusCode.ServiceUnavailable, "");

        // When
        var result = await ChangeAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
