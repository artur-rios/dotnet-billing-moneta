using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;
using static ArturRios.Billing.Moneta.Tests.Support.SubscriptionTestSupport;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-05: the app moves a subscription to another plan or cycle (FR-SU-01, FR-SU-02, FR-HT-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderPlanChangeTests
{
    private const string Key = "plan-key-1";

    private static Task<BillingResult<bool>> ChangeAsync(MonetaTestProvider test, string plan = "pro",
        BillingCycles cycle = BillingCycles.Yearly, string key = Key) =>
        test.Provider.ChangePlanAsync(MonetaPayloads.SubscriptionId, plan, cycle, key, Token);

    [Fact]
    public async Task GivenAMappedPlan_WhenTheAppChangesTheSubscription_ThenMonetaGetsItsPriceUnderTheKey()
    {
        // Given
        var test = Answering(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test);

        // Then (steps 2 to 4)
        Assert.Equal((BillingOutcomes.Ok, true), (result.Outcome, result.Value));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Post, ChangePath, Key), (request.Method, request.Path,
            request.Headers["Idempotency-Key"]));
        var body = Body(test);
        Assert.Equal(ProYearly, body.GetProperty("priceId").GetString());
        Assert.False(body.TryGetProperty("quantity", out _));
    }

    [Fact]
    public async Task GivenACheaperPriceMonetaSchedules_WhenTheAppChangesTheSubscription_ThenItIsStillOk()
    {
        // Given (AF-03)
        var subscription = MonetaPayloads.Subscription("Active");
        subscription["scheduledPriceId"] = ProMonthly;
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, ChangePath, HttpStatusCode.OK, MonetaPayloads.Ok(subscription));

        // When
        var result = await ChangeAsync(test, cycle: BillingCycles.Monthly);

        // Then
        Assert.Equal((BillingOutcomes.Ok, true), (result.Outcome, result.Value));
    }

    [Theory]
    [InlineData("", BillingErrorCodes.IdempotencyKeyMissing)]
    [InlineData("x256", BillingErrorCodes.IdempotencyKeyTooLong)]
    public async Task GivenABadKey_WhenTheAppChangesThePlan_ThenItIsRefusedAndMonetaIsNotCalled(string key,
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
    [InlineData("team")]
    [InlineData("ebook")]
    public async Task GivenAPlanNotInTheMap_WhenTheAppChangesThePlan_ThenItIsUnknownAndMonetaIsNotCalled(
        string plan)
    {
        // Given (AF-02)
        var test = Answering(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test, plan);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, BillingErrorCodes.UnknownPlan), (result.Outcome, result.ErrorCode));
        Assert.Empty(test.Handler.Requests);
    }

    [Fact]
    public async Task GivenMonetaRefusesTheChange_WhenTheAppChangesThePlan_ThenItIsRejectedWithItsCode()
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, ChangePath, HttpStatusCode.Conflict,
            MonetaPayloads.Refused("moneta.subscription_canceled"));

        // When
        var result = await ChangeAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.subscription_canceled"), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenMonetaUnreachable_WhenTheAppChangesThePlan_ThenItIsUnavailable()
    {
        // Given (AF-05)
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Post, ChangePath);

        // When
        var result = await ChangeAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
