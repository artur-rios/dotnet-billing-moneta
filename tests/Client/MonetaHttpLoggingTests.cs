using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Client;

/// <summary>What a failed call logs, and what it never logs (FR-HT-09, NFR-01).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaHttpLoggingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static readonly CheckoutRequest s_request = CheckoutRequest.ForSubscription("pro", BillingCycles.Monthly,
        "secret-order-ref", CheckoutStyles.Hosted, customerId: MonetaPayloads.CustomerId,
        customerEmail: "ada@example.com");

    private static void NothingSensitive(MonetaTestProvider test)
    {
        foreach (var sensitive in new[]
                 {
                     ApiKey, Secret, "secret-order-ref", "ada@example.com", MonetaPayloads.CustomerId,
                     MonetaPayloads.CheckoutId, "idempotency-key-sentinel", ProMonthly
                 })
        {
            Assert.DoesNotContain(sensitive, test.Logged);
        }
    }

    [Fact]
    public async Task GivenARefusal_WhenItIsLogged_ThenTheMethodPathTemplateStatusAndCodeAreAll()
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, HttpStatusCode.UnprocessableEntity,
            MonetaPayloads.Refused("moneta.price_archived"));

        // When
        await test.Provider.CreateCheckoutAsync(s_request, "idempotency-key-sentinel", Token);

        // Then
        var line = Assert.Single(test.Logs.Lines);
        Assert.Contains("POST", line.Message);
        Assert.Contains("/checkouts", line.Message);
        Assert.Contains("422", line.Message);
        Assert.Contains("moneta.price_archived", line.Message);
        NothingSensitive(test);
    }

    [Fact]
    public async Task GivenAFailureWhoseBodyEchoesTheRequest_WhenItIsLogged_ThenTheBodyIsNot()
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, HttpStatusCode.InternalServerError,
            $"{{\"echo\":\"{ApiKey} ada@example.com secret-order-ref\"}}");

        // When
        await test.Provider.CreateCheckoutAsync(s_request, "idempotency-key-sentinel", Token);

        // Then
        Assert.Contains("500", Assert.Single(test.Logs.Lines).Message);
        NothingSensitive(test);
    }

    [Fact]
    public async Task GivenANetworkFailure_WhenItIsLogged_ThenOnlyTheMethodAndPathTemplateAre()
    {
        // Given
        var test = Create();
        test.Handler.AnswerNetworkFailure(HttpMethod.Post, CheckoutsPath);

        // When
        await test.Provider.CreateCheckoutAsync(s_request, "idempotency-key-sentinel", Token);

        // Then
        var line = Assert.Single(test.Logs.Lines);
        Assert.Contains("/checkouts", line.Message);
        Assert.Null(line.Exception);
        NothingSensitive(test);
    }

    [Fact]
    public async Task GivenASuccess_WhenTheCallIsMade_ThenTheClientFactoryLogsNothing()
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Post, CheckoutsPath, HttpStatusCode.Created,
            MonetaPayloads.Ok(MonetaPayloads.Checkout()));

        // When
        await test.Provider.CreateCheckoutAsync(s_request, "idempotency-key-sentinel", Token);

        // Then
        Assert.Empty(test.Logs.Lines);
    }
}
