using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Client;

/// <summary>How Moneta's answers become results, through UC-02's call (FR-HT-03 – FR-HT-11).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaClientTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly CheckoutRequest s_request =
        CheckoutRequest.ForSubscription("pro", BillingCycles.Monthly, "order-1", CheckoutStyles.Hosted);

    private static Task<BillingResult<CheckoutSession>> StartAsync(MonetaTestProvider test,
        CancellationToken? token = null) =>
        test.Provider.CreateCheckoutAsync(s_request, "key-1", token ?? Token);

    private static MonetaTestProvider Answering(HttpStatusCode status, string? body,
        string mediaType = "application/json")
    {
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, status, body, mediaType);

        return test;
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task GivenARefusalWithMonetasCode_WhenTheCallIsAnswered_ThenItIsRejectedWithTheFirstCode(
        HttpStatusCode status)
    {
        // Given (AF-10, FR-HT-04)
        var test = Answering(status, MonetaPayloads.Refused("moneta.price_archived", "moneta.other"));

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.price_archived"), (result.Outcome, result.ErrorCode));
    }

    [Theory]
    [InlineData("<html>Not found</html>", "text/html")]
    [InlineData("{\"title\":\"Not Found\",\"status\":404}", "application/problem+json")]
    [InlineData("", "application/json")]
    public async Task GivenA4xxThatIsNotADataOutput_WhenTheCallIsAnswered_ThenItIsRejectedWithNoCode(string body,
        string mediaType)
    {
        // Given
        var test = Answering(HttpStatusCode.NotFound, body, mediaType);

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, null), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenA4xxDataOutputWithNoErrors_WhenTheCallIsAnswered_ThenItIsRejectedWithNoCode()
    {
        // Given
        var test = Answering(HttpStatusCode.UnprocessableEntity, MonetaPayloads.Refused());

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, null), (result.Outcome, result.ErrorCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task GivenARateLimitOrAServerFailure_WhenTheCallIsAnswered_ThenItIsUnavailable(
        HttpStatusCode status)
    {
        // Given (AF-11, FR-HT-05, FR-HT-06)
        var test = Answering(status, MonetaPayloads.Refused("moneta.busy"));

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Unavailable, null), (result.Outcome, result.ErrorCode));
    }

    [Fact]
    public async Task GivenATimeout_WhenTheCallIsMade_ThenItIsUnavailable()
    {
        // Given
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Post, CheckoutsPath);

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenANetworkFailure_WhenTheCallIsMade_ThenItIsUnavailable()
    {
        // Given
        var test = Create();
        test.Handler.AnswerNetworkFailure(HttpMethod.Post, CheckoutsPath);

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    public static TheoryData<string> UnusableAnswers => new()
    {
        // Not a DataOutput.
        "<html>ok</html>",
        "{\"id\":\"" + MonetaPayloads.CheckoutId + "\"}",
        // success false.
        "{\"data\":null,\"messages\":[],\"errors\":[],\"success\":false}",
        // data null.
        MonetaPayloads.Ok(null),
        // data without the page's address, or with one that is not absolute.
        MonetaPayloads.Ok(MonetaPayloads.Checkout(url: null)),
        MonetaPayloads.Ok(MonetaPayloads.Checkout(url: "/checkout/1")),
        // data of another shape.
        MonetaPayloads.Ok(new[] { 1, 2 }),
        MonetaPayloads.Ok(new { id = 7, url = 8 })
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task GivenA2xxWithoutAUsableCheckout_WhenTheCallIsAnswered_ThenItIsUnavailable(string body)
    {
        // Given (AF-13, FR-HT-07)
        var test = Answering(HttpStatusCode.Created, body);

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenAnAnswerWithFieldsThePackageDoesNotKnow_WhenItIsRead_ThenTheyAreIgnored()
    {
        // Given (FR-HT-11)
        var checkout = MonetaPayloads.Checkout();
        checkout["somethingNew"] = new { nested = true };
        var test = Answering(HttpStatusCode.Created, MonetaPayloads.Ok(checkout));

        // When
        var result = await StartAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
    }

    [Fact]
    public async Task GivenTheCallersCancellation_WhenTheCallIsMade_ThenItPropagates()
    {
        // Given (AF-14, FR-HT-10)
        var test = Answering(HttpStatusCode.Created, MonetaPayloads.Ok(MonetaPayloads.Checkout()));
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        // When / Then
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => StartAsync(test, source.Token));
    }
}
