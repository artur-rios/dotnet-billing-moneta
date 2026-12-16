using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;
using static ArturRios.Billing.Moneta.Tests.Support.SubscriptionTestSupport;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-08: the app asks whether Moneta canceled a subscription (FR-SU-06 – FR-SU-08).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderSubscriptionStateTests
{
    private static Task<BillingResult<SubscriptionCancellationStates>> ReadAsync(MonetaTestProvider test) =>
        test.Provider.GetSubscriptionStateAsync(MonetaPayloads.SubscriptionId, Token);

    [Theory]
    [InlineData("Canceled", SubscriptionCancellationStates.Canceled)]
    [InlineData("Trialing", SubscriptionCancellationStates.NotCanceled)]
    [InlineData("Active", SubscriptionCancellationStates.NotCanceled)]
    [InlineData("PastDue", SubscriptionCancellationStates.NotCanceled)]
    [InlineData("Suspended", SubscriptionCancellationStates.NotCanceled)]
    public async Task GivenADocumentedState_WhenTheAppAsks_ThenMonetasWordIsAnswered(string state,
        SubscriptionCancellationStates expected)
    {
        // Given (main flow, AF-01)
        var test = Answering(HttpMethod.Get, SubscriptionPath, state);

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Ok, expected), (result.Outcome, result.Value));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Get, SubscriptionPath), (request.Method, request.Path));
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
    }

    [Fact]
    public async Task GivenAStateMonetaDoesNotDocument_WhenTheAppAsks_ThenItIsUnavailableAndLogged()
    {
        // Given (AF-02)
        var test = Answering(HttpMethod.Get, SubscriptionPath, "Paused");

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        var line = Assert.Single(test.Logs.Lines);
        Assert.Contains("/subscriptions/{id}", line.Message);
        Assert.Contains("Paused", line.Message);
        Assert.DoesNotContain(MonetaPayloads.SubscriptionId, test.Logged);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GivenMonetaRefusingOrFailingTheRead_WhenTheAppAsks_ThenItIsUnavailableNeverCanceled(
        HttpStatusCode status)
    {
        // Given (AF-03)
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, SubscriptionPath, status, MonetaPayloads.Refused("moneta.subscription_not_found"));

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Unavailable, null), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenATimeout_WhenTheAppAsks_ThenItIsUnavailable()
    {
        // Given (AF-03)
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Get, SubscriptionPath);

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
