using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;
using static ArturRios.Billing.Moneta.Tests.Support.SubscriptionTestSupport;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-07: the app cancels a subscription at once or at period end (FR-SU-05, FR-HT-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderSubscriptionCancelTests
{
    private const string Key = "cancel-sub-key-1";

    private static Task<BillingResult<bool>> CancelAsync(MonetaTestProvider test,
        SubscriptionCancellationTimings timing = SubscriptionCancellationTimings.Immediately, string key = Key) =>
        test.Provider.CancelSubscriptionAsync(MonetaPayloads.SubscriptionId, timing, key, Token);

    [Theory]
    [InlineData(SubscriptionCancellationTimings.Immediately, "Immediately", "Canceled")]
    [InlineData(SubscriptionCancellationTimings.AtPeriodEnd, "AtPeriodEnd", "Active")]
    public async Task GivenATiming_WhenTheAppCancels_ThenMonetaGetsItUnderTheKey(
        SubscriptionCancellationTimings timing, string sent, string state)
    {
        // Given (main flow, AF-02)
        var test = Answering(HttpMethod.Post, CancelPath, state);

        // When
        var result = await CancelAsync(test, timing);

        // Then
        Assert.Equal((BillingOutcomes.Ok, true), (result.Outcome, result.Value));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Post, CancelPath, Key), (request.Method, request.Path,
            request.Headers["Idempotency-Key"]));
        Assert.Equal(sent, Body(test).GetProperty("timing").GetString());
    }

    [Theory]
    [InlineData("", BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData("x256", BillingErrorCodes.IdempotencyKeyTooLong)]
    public async Task GivenABadKey_WhenTheAppCancels_ThenItIsRefusedAndMonetaIsNotCalled(string key, string code)
    {
        // Given (AF-01)
        var test = Answering(HttpMethod.Post, CancelPath);

        // When
        var result = await CancelAsync(test, key: key == "x256" ? new string('k', 256) : key);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, code), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenATimingTheCoreDoesNotDefine_WhenTheAppCancels_ThenMonetaIsNotCalled()
    {
        // Given
        var test = Answering(HttpMethod.Post, CancelPath);

        // When
        var result = await CancelAsync(test, (SubscriptionCancellationTimings)42);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenASubscriptionAlreadyCanceled_WhenMonetaRefuses_ThenItIsRejectedWithItsCode()
    {
        // Given (AF-03)
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CancelPath, HttpStatusCode.Conflict,
            MonetaPayloads.Refused("moneta.subscription_canceled"));

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.subscription_canceled"), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenMonetaUnreachable_WhenTheAppCancels_ThenItIsUnavailable()
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.AnswerNetworkFailure(HttpMethod.Post, CancelPath);

        // When
        var result = await CancelAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
