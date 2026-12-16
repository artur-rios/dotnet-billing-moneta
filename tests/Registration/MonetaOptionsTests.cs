using ArturRios.Billing.Moneta.Registration;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Moneta.Tests.Registration;

/// <summary>UC-01: the app registers ready options, checked by the settings' rules (FR-RG-02).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaOptionsTests
{
    private static MonetaOptions Valid() => new()
    {
        BaseUrl = new Uri("https://moneta.example.com"),
        ApiKey = "moneta-api-key-sentinel",
        WebhookSecret = "whsec_bW9uZXRhLXRlc3Qtc2VjcmV0",
        Prices = PlanMap.Parse("pro:price-1:price-2", "prices")
    };

    private static InvalidOperationException Fails(MonetaOptions options,
        MonetaRegistrationOptions? registration = null) =>
        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddMonetaBilling(options, registration));

    [Fact]
    public void GivenValidOptions_WhenTheAppRegistersThem_ThenMonetaIsItsProvider()
    {
        // Given
        var services = new ServiceCollection().AddLogging().AddMonetaBilling(Valid()).BuildServiceProvider();

        // When
        var provider = services.GetRequiredService<IBillingProvider>();

        // Then
        Assert.Equal("moneta", provider.Name);
        Assert.Same(services.GetRequiredService<MonetaOptions>(), services.GetRequiredService<MonetaOptions>());
    }

    [Fact]
    public void GivenAnHttpBaseAddressOffLocalhost_WhenTheAppRegistersIt_ThenStartUpNamesTheOption()
    {
        // When
        var failure = Fails(Valid() with { BaseUrl = new Uri("http://moneta.example.com") });

        // Then
        Assert.Contains(nameof(MonetaOptions.BaseUrl), failure.Message);
    }

    [Fact]
    public void GivenABlankKeyAndNoPrices_WhenTheAppRegistersThem_ThenStartUpNamesBoth()
    {
        // When
        var failure = Fails(Valid() with { ApiKey = " ", Prices = null! });

        // Then
        Assert.Contains(nameof(MonetaOptions.ApiKey), failure.Message);
        Assert.Contains(nameof(MonetaOptions.Prices), failure.Message);
    }

    [Fact]
    public void GivenASecretNotInTheStandardForm_WhenTheAppRegistersIt_ThenStartUpNamesItAndNotItsValue()
    {
        // When
        var failure = Fails(Valid() with { WebhookSecret = "whsec_%%%" });

        // Then
        Assert.Contains(nameof(MonetaOptions.WebhookSecret), failure.Message);
        Assert.DoesNotContain("%%%", failure.Message);
    }

    [Fact]
    public void GivenAnHttpReturnAddressOffLocalhost_WhenTheAppRegistersIt_ThenStartUpNamesTheOption()
    {
        // When
        var failure = Fails(Valid() with { ReturnUrl = new Uri("http://app.example.com/account") });

        // Then
        Assert.Contains(nameof(MonetaOptions.ReturnUrl), failure.Message);
    }

    [Fact]
    public void GivenPlanCodesTheOptionsLack_WhenTheAppRegistersThem_ThenStartUpNamesTheMissingCode()
    {
        // When
        var failure = Fails(Valid(), new MonetaRegistrationOptions { PlanCodes = ["pro", "team"] });

        // Then
        Assert.Contains("'team'", failure.Message);
    }
}
