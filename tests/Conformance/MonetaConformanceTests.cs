using ArturRios.Billing.Moneta.Provider;
using ArturRios.Billing.Testing;

namespace ArturRios.Billing.Moneta.Tests.Conformance;

/// <summary>
///     The conformance kit's suite for Moneta. The kit's 0.4.0 ships the suite's base, which validates the capability
///     declaration and builds the provider from <see cref="MonetaFixture" />'s settings for every check; the checks below
///     run through it.
/// </summary>
public sealed class MonetaConformanceTests : ConformanceSuite<MonetaFixture>
{
    [Fact]
    public Task GivenTheCatalogsSettings_WhenTheKitRegistersTheProvider_ThenItIsMonetaAndCallsNothing() =>
        CheckAsync(context =>
        {
            Assert.IsType<MonetaBillingProvider>(context.Provider);
            Assert.Equal("moneta", context.Provider.Name);
            Assert.Empty(context.Stub.Calls);

            return Task.CompletedTask;
        });

    [Fact]
    public Task GivenAValidKey_WhenTheKitStartsACheckout_ThenTheStubSeesItWithTheReferenceAndItsProof() =>
        CheckAsync(async context =>
        {
            context.Stub.Answer(ProviderOperations.CreateCheckout, StubAnswer.Ok());

            var result = await context.Provider.CreateCheckoutAsync(
                CheckoutRequest.ForSubscription(context.Catalog.PlanCode, BillingCycles.Monthly, "kit-ref",
                    CheckoutStyles.Hosted), "kit-key", TestContext.Current.CancellationToken);

            Assert.Equal(BillingOutcomes.Ok, result.Outcome);
            var call = Assert.Single(context.Stub.Calls);
            Assert.Equal(("kit-key", "kit-ref"), (call.IdempotencyKey, call.Reference));
            Assert.True(ReferenceProof.Verifies(call.Reference, call.Proof, context.Fixture.WebhookSecret));
        });

    [Fact]
    public Task GivenEveryDeclaredCheckoutStatus_WhenTheKitReadsIt_ThenItMapsAsDeclared() =>
        CheckAsync(async context =>
        {
            foreach (var status in context.Capabilities.CheckoutStatuses)
            {
                context.Stub.Answer(ProviderOperations.GetCheckoutState, StubAnswer.Status(status.RawStatus));

                var result = await context.Provider.GetCheckoutStateAsync(MonetaPayloadsId,
                    TestContext.Current.CancellationToken);

                Assert.Equal((status.State, status.RawStatus), (result.Value!.State, result.Value.RawStatus));
            }
        });

    [Fact]
    public Task GivenAnOpenCheckout_WhenTheKitCancelsIt_ThenTheKeyReachesTheCancelOnly() =>
        CheckAsync(async context =>
        {
            context.Stub.Answer(ProviderOperations.CancelCheckout, StubAnswer.Status("Open"));

            var result = await context.Provider.CancelCheckoutAsync(MonetaPayloadsId, "kit-cancel-key",
                TestContext.Current.CancellationToken);

            Assert.Equal(CheckoutCancellationStates.Canceled, result.Value!.State);
            Assert.Equal("kit-cancel-key", Assert.Single(context.Stub.Calls,
                call => call.Operation == ProviderOperations.CancelCheckout).IdempotencyKey);
        });

    [Fact]
    public Task GivenADeliverySignedByTheFixturesSigner_WhenTheKitReadsIt_ThenItIsAnEventWithinTheTolerance() =>
        CheckAsync(context =>
        {
            const string body =
                "{\"id\":\"evt-kit\",\"type\":\"bill.paid\",\"createdAt\":\"2026-01-15T12:00:00Z\",\"data\":{}}";
            var now = context.Clock.GetUtcNow();

            Assert.IsType<WebhookReading.Event>(
                context.Provider.ReadWebhook(context.Signer.Sign(body, now - context.Capabilities.WebhookTolerance),
                    body, now));
            Assert.IsType<WebhookReading.Invalid>(context.Provider.ReadWebhook(
                context.Signer.Sign(body, now - context.Capabilities.WebhookTolerance - TimeSpan.FromSeconds(1)),
                body, now));

            return Task.CompletedTask;
        });

    private const string MonetaPayloadsId = Support.MonetaPayloads.CheckoutId;
}
