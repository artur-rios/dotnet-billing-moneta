using System.Net;
using System.Text.Json;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-09: the app sends a signed-in customer to Moneta's customer area (FR-PP-01, FR-PP-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderPortalTests
{
    private const string Path = $"/api/v1/customers/{MonetaPayloads.CustomerId}/session-links";
    private const string LinkUrl = "https://moneta.example.com/customer-area/session/abc123";

    private static object Link(string url = LinkUrl) => new { url, expiresAt = "2026-12-16T12:15:00Z" };

    private static MonetaTestProvider Answering(Dictionary<string, string?>? settings = null)
    {
        var test = Create(settings);
        test.Handler.Answer(HttpMethod.Post, Path, HttpStatusCode.Created, MonetaPayloads.Ok(Link()));

        return test;
    }

    private static Task<BillingResult<Uri>> OpenAsync(MonetaTestProvider test, string? subscriptionId = null) =>
        test.Provider.CreatePortalSessionAsync(MonetaPayloads.CustomerId, subscriptionId,
            TestContext.Current.CancellationToken);

    private static JsonElement Body(MonetaTestProvider test) =>
        JsonDocument.Parse(Assert.Single(test.Handler.Requests).Body!).RootElement;

    [Fact]
    public async Task GivenACustomer_WhenTheAppOpensThePortal_ThenItGetsTheLinkWithTheReturnAddressSent()
    {
        // Given
        var test = Answering();

        // When
        var result = await OpenAsync(test);

        // Then (steps 2 and 3)
        Assert.Equal((BillingOutcomes.Ok, new Uri(LinkUrl)), (result.Outcome, result.Value));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Post, Path), (request.Method, request.Path));
        Assert.False(request.Headers.ContainsKey("Idempotency-Key"));
        Assert.Equal("https://app.example.com/account", Body(test).GetProperty("returnUrl").GetString());
    }

    [Fact]
    public async Task GivenASubscriptionId_WhenTheAppOpensThePortal_ThenItIsNotSent()
    {
        // Given (AF-01, FR-PP-02)
        var test = Answering();

        // When
        var result = await OpenAsync(test, MonetaPayloads.SubscriptionId);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.Equal(Path, Assert.Single(test.Handler.Requests).Path);
        Assert.DoesNotContain(MonetaPayloads.SubscriptionId, Assert.Single(test.Handler.Requests).Body);
    }

    [Fact]
    public async Task GivenNoReturnAddress_WhenTheAppOpensThePortal_ThenNoneIsSent()
    {
        // Given (AF-02)
        var settings = Settings();
        settings.Remove("APP_MONETA_RETURN_URL");
        var test = Answering(settings);

        // When
        var result = await OpenAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.False(Body(test).TryGetProperty("returnUrl", out _));
    }

    [Fact]
    public async Task GivenAnUnknownCustomer_WhenMonetaRefuses_ThenItIsRejectedWithItsCode()
    {
        // Given (AF-03)
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, Path, HttpStatusCode.NotFound,
            MonetaPayloads.Refused("moneta.customer_not_found"));

        // When
        var result = await OpenAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Rejected, "moneta.customer_not_found"), (result.Outcome, result.ErrorCode));
    }

    [Theory]
    [InlineData("")]
    [InlineData("/customer-area/session/abc")]
    [InlineData("ftp://moneta.example.com/x")]
    public async Task GivenALinkThatIsNotAWebAddress_WhenTheAppOpensThePortal_ThenItIsUnavailable(string url)
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, Path, HttpStatusCode.Created, MonetaPayloads.Ok(Link(url)));

        // When
        var result = await OpenAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task GivenMonetaUnreachable_WhenTheAppOpensThePortal_ThenItIsUnavailable()
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Post, Path);

        // When
        var result = await OpenAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
