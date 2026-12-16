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
}
