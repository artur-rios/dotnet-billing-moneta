using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-03: the app reads where a checkout stands (FR-CK-11, FR-CK-12).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderCheckoutStateTests
{
    private const string Path = $"{CheckoutsPath}/{MonetaPayloads.CheckoutId}";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static MonetaTestProvider Answering(HttpStatusCode status, string body)
    {
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, status, body);

        return test;
    }

    [Theory]
    [InlineData("Open", CheckoutStates.Open)]
    [InlineData("Processing", CheckoutStates.Processing)]
    [InlineData("Paid", CheckoutStates.Paid)]
    [InlineData("Failed", CheckoutStates.Failed)]
    [InlineData("Expired", CheckoutStates.Expired)]
    [InlineData("Canceled", CheckoutStates.Canceled)]
    public async Task GivenADocumentedState_WhenTheAppReadsTheCheckout_ThenItIsMappedAndKeptAsTheRawStatus(
        string state, CheckoutStates expected)
    {
        // Given
        var test = Answering(HttpStatusCode.OK, MonetaPayloads.Ok(MonetaPayloads.Checkout(state)));

        // When
        var result = await test.Provider.GetCheckoutStateAsync(MonetaPayloads.CheckoutId, Token);

        // Then (steps 2 to 4)
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal((expected, state), (result.Value!.State, result.Value.RawStatus));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Get, Path), (request.Method, request.Path));
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
    }

    [Fact]
    public async Task GivenAStateMonetaDoesNotDocument_WhenTheAppReadsTheCheckout_ThenItIsUnavailableAndLogged()
    {
        // Given (AF-01)
        var test = Answering(HttpStatusCode.OK, MonetaPayloads.Ok(MonetaPayloads.Checkout("Abandoned")));

        // When
        var result = await test.Provider.GetCheckoutStateAsync(MonetaPayloads.CheckoutId, Token);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        var line = Assert.Single(test.Logs.Lines);
        Assert.Contains("/checkouts/{id}", line.Message);
        Assert.Contains("Abandoned", line.Message);
        Assert.DoesNotContain(MonetaPayloads.CheckoutId, test.Logged);
    }

    [Theory]
    [InlineData("open")]
    [InlineData("")]
    public async Task GivenAStateInAnotherCaseOrEmpty_WhenTheAppReadsTheCheckout_ThenItIsUnavailable(string state)
    {
        // Given
        var test = Answering(HttpStatusCode.OK, MonetaPayloads.Ok(MonetaPayloads.Checkout(state)));

        // When
        var result = await test.Provider.GetCheckoutStateAsync(MonetaPayloads.CheckoutId, Token);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenACheckoutMonetaDoesNotKnow_WhenTheAppReadsIt_ThenItIsRejectedWithMonetasCode()
    {
        // Given (AF-02)
        var test = Answering(HttpStatusCode.NotFound, MonetaPayloads.Refused("moneta.checkout_not_found"));

        // When
        var result = await test.Provider.GetCheckoutStateAsync(MonetaPayloads.CheckoutId, Token);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.checkout_not_found"), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenMonetaFailing_WhenTheAppReadsTheCheckout_ThenItIsUnavailable()
    {
        // Given (AF-03)
        var test = Answering(HttpStatusCode.InternalServerError, "oops");

        // When
        var result = await test.Provider.GetCheckoutStateAsync(MonetaPayloads.CheckoutId, Token);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenAnIdWithCharactersOfAPath_WhenTheAppReadsTheCheckout_ThenTheyAreEscaped()
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, $"{CheckoutsPath}/a%2Fb", HttpStatusCode.NotFound,
            MonetaPayloads.Refused("moneta.checkout_not_found"));

        // When
        var result = await test.Provider.GetCheckoutStateAsync("a/b", Token);

        // Then
        Assert.Equal(BillingOutcomes.Rejected, result.Outcome);
    }
}
