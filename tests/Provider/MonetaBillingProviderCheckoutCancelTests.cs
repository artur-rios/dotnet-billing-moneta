using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-04: the app cancels a checkout, learning how it ended (FR-CK-13 – FR-CK-17, FR-HT-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderCheckoutCancelTests
{
    private const string Key = "cancel-key-1";
    private const string Path = $"{CheckoutsPath}/{MonetaPayloads.CheckoutId}";
    private const string CancelPath = $"{Path}/cancel";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static MonetaTestProvider Reading(string state)
    {
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, HttpStatusCode.OK,
            MonetaPayloads.Ok(MonetaPayloads.Checkout(state)));

        return test;
    }

    private static Task<BillingResult<CheckoutCancellation>> CancelAsync(MonetaTestProvider test,
        string key = Key) => test.Provider.CancelCheckoutAsync(MonetaPayloads.CheckoutId, key, Token);

    [Fact]
    public async Task GivenAnOpenCheckout_WhenTheAppCancelsIt_ThenMonetaCancelsItUnderTheKey()
    {
        // Given
        var test = Reading("Open");
        test.Handler.Answer(HttpMethod.Post, CancelPath, HttpStatusCode.OK,
            MonetaPayloads.Ok(MonetaPayloads.Checkout("Canceled")));

        // When
        var result = await CancelAsync(test);

        // Then (steps 2 to 4)
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal((CheckoutCancellationStates.Canceled, null), (result.Value!.State, result.Value.ExpiresAt));
        Assert.Equal([(HttpMethod.Get, Path), (HttpMethod.Post, CancelPath)],
            test.Handler.Requests.Select(request => (request.Method, request.Path)));
        Assert.False(test.Handler.Requests[0].Headers.ContainsKey("Idempotency-Key"));
        Assert.Equal(Key, test.Handler.Requests[1].Headers["Idempotency-Key"]);
    }

    [Theory]
    [InlineData("", BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData("x256", BillingErrorCodes.IdempotencyKeyTooLong)]
    public async Task GivenABadKey_WhenTheAppCancelsACheckout_ThenItIsRefusedAndMonetaIsNotCalled(string key,
        string code)
    {
        // Given (AF-01)
        var test = Reading("Open");

        // When
        var result = await CancelAsync(test, key == "x256" ? new string('k', 256) : key);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, code), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Theory]
    [InlineData("Expired", CheckoutCancellationStates.AlreadyExpired)]
    [InlineData("Paid", CheckoutCancellationStates.AlreadyPaid)]
    [InlineData("Canceled", CheckoutCancellationStates.Canceled)]
    public async Task GivenACheckoutThatEnded_WhenTheAppCancelsIt_ThenItSaysHowAndSendsNoChange(string state,
        CheckoutCancellationStates expected)
    {
        // Given (AF-02, AF-03, AF-04)
        var test = Reading(state);

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal(expected, result.Value!.State);
        Assert.Equal(HttpMethod.Get, Assert.Single(test.Handler.Requests).Method);
    }

    [Theory]
    [InlineData("Processing")]
    [InlineData("Failed")]
    public async Task GivenAPaymentUnderWay_WhenTheAppCancelsTheCheckout_ThenItIsNotCancelableUntilItExpires(
        string state)
    {
        // Given (AF-05)
        var test = Reading(state);

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal((CheckoutCancellationStates.NotCancelable, MonetaPayloads.ExpiresAt),
            (result.Value!.State, result.Value.ExpiresAt));
        Assert.Equal(HttpMethod.Get, Assert.Single(test.Handler.Requests).Method);
    }

    [Fact]
    public async Task GivenAProcessingCheckoutWithoutItsExpiry_WhenTheAppCancelsIt_ThenItIsUnavailable()
    {
        // Given: NotCancelable needs the expiry, which Moneta always sends
        var checkout = MonetaPayloads.Checkout("Processing");
        checkout["expiresAt"] = null;
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, HttpStatusCode.OK, MonetaPayloads.Ok(checkout));

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        Assert.Single(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenAStateMonetaDoesNotDocument_WhenTheAppCancelsTheCheckout_ThenItIsUnavailable()
    {
        // Given (AF-06)
        var test = Reading("Abandoned");

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        Assert.Single(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenTheCheckoutLeftOpenInBetween_WhenMonetaRefusesTheCancel_ThenItIsRejectedWithItsCode()
    {
        // Given (AF-07)
        var test = Reading("Open");
        test.Handler.Answer(HttpMethod.Post, CancelPath, HttpStatusCode.Conflict,
            MonetaPayloads.Refused("moneta.checkout_not_open"));

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.checkout_not_open"), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenTheReadFails_WhenTheAppCancelsTheCheckout_ThenItIsUnavailableAndNoChangeIsSent()
    {
        // Given (AF-08)
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Get, Path);

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        Assert.Single(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenTheCancelFails_WhenTheAppCancelsTheCheckout_ThenItIsUnavailable()
    {
        // Given (AF-08)
        var test = Reading("Open");
        test.Handler.AnswerNetworkFailure(HttpMethod.Post, CancelPath);

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenACheckoutMonetaDoesNotKnow_WhenTheAppCancelsIt_ThenItIsRejectedWithMonetasCode()
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, HttpStatusCode.NotFound,
            MonetaPayloads.Refused("moneta.checkout_not_found"));

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.checkout_not_found"), (result.Outcome, result.ErrorCode));
    }
}
