using ArturRios.Billing.Moneta.Provider;
using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace ArturRios.Billing.Moneta.Tests.Registration;

/// <summary>UC-01: the app registers Moneta from settings read under its own prefix (FR-RG-01, FR-RG-03 – FR-RG-12).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingRegistrationTests
{
    private const string Prefix = "APP";
    private const string ApiKey = "moneta-api-key-sentinel";
    private const string Secret = "whsec_bW9uZXRhLXRlc3Qtc2VjcmV0";
    private const string ProMonthly = "0b1f6f3e-0000-4000-8000-000000000001";
    private const string ProYearly = "0b1f6f3e-0000-4000-8000-000000000002";
    private const string Ebook = "0b1f6f3e-0000-4000-8000-000000000003";

    private static Dictionary<string, string?> Settings() => new()
    {
        ["APP_MONETA_BASE_URL"] = "https://moneta.example.com",
        ["APP_MONETA_API_KEY"] = ApiKey,
        ["APP_MONETA_WEBHOOK_SECRET"] = Secret,
        ["APP_MONETA_PRICE_IDS"] = $"pro:{ProMonthly}:{ProYearly},ebook:{Ebook}",
        ["APP_MONETA_COUPON_IDS"] = "launch:LAUNCH10",
        ["APP_MONETA_SUCCESS_URL"] = "https://app.example.com/billing/done",
        ["APP_MONETA_CANCEL_URL"] = "https://app.example.com/billing",
        ["APP_MONETA_RETURN_URL"] = "https://app.example.com/account"
    };

    private static (ServiceProvider Services, ProgrammableHttpHandler Handler) Register(
        Dictionary<string, string?> settings, MonetaRegistrationOptions? options = null)
    {
        var handler = new ProgrammableHttpHandler();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMonetaBilling(name => settings.GetValueOrDefault(name), Prefix, options);
        services.AddHttpClient(MonetaBillingRegistration.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        return (services.BuildServiceProvider(), handler);
    }

    private static InvalidOperationException Fails(Dictionary<string, string?> settings,
        MonetaRegistrationOptions? options = null) =>
        Assert.Throws<InvalidOperationException>(() => Register(settings, options));

    [Fact]
    public void GivenEverySetting_WhenTheAppRegisters_ThenMonetaIsItsProviderAndNothingIsCalled()
    {
        // Given
        var (services, handler) = Register(Settings());

        // When
        var provider = services.GetRequiredService<IBillingProvider>();

        // Then
        Assert.IsType<MonetaBillingProvider>(provider);
        Assert.Equal("moneta", provider.Name);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public void GivenTheRegisteredClient_WhenItIsBuilt_ThenItCallsTheAppApiWithTheKeyAndA15SecondTimeout()
    {
        // Given
        var (services, _) = Register(Settings());

        // When
        var client = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(MonetaBillingRegistration.HttpClientName);

        // Then (FR-RG-04, FR-HT-01, FR-HT-08)
        Assert.Equal(new Uri("https://moneta.example.com/api/v1/"), client.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(15), client.Timeout);
        Assert.Equal($"Bearer {ApiKey}", client.DefaultRequestHeaders.Authorization?.ToString());
    }

    [Fact]
    public void GivenOnlyTheRequiredSettings_WhenTheAppRegisters_ThenTheOptionalOnesAreLeftEmpty()
    {
        // Given
        var settings = Settings();
        settings.Remove("APP_MONETA_COUPON_IDS");
        settings.Remove("APP_MONETA_SUCCESS_URL");
        settings.Remove("APP_MONETA_CANCEL_URL");
        settings.Remove("APP_MONETA_RETURN_URL");

        // When
        var (services, _) = Register(settings);

        // Then
        var options = services.GetRequiredService<MonetaOptions>();
        Assert.Equal((null, null, null), (options.SuccessUrl, options.CancelUrl, options.ReturnUrl));
        Assert.Null(options.Coupons.IdFor("launch"));
        Assert.Equal(ProYearly, options.Prices.IdFor("pro", BillingCycles.Yearly));
        Assert.Equal(Ebook, options.Prices.IdFor("ebook", null));
    }

    [Fact]
    public void GivenSeveralRequiredSettingsMissingOrBlank_WhenTheAppRegisters_ThenStartUpNamesEachAndNoValue()
    {
        // Given (AF-01)
        var settings = Settings();
        settings.Remove("APP_MONETA_BASE_URL");
        settings["APP_MONETA_API_KEY"] = "  ";
        settings.Remove("APP_MONETA_WEBHOOK_SECRET");
        settings.Remove("APP_MONETA_PRICE_IDS");

        // When
        var failure = Fails(settings);

        // Then
        foreach (var name in new[]
                 {
                     "APP_MONETA_BASE_URL", "APP_MONETA_API_KEY", "APP_MONETA_WEBHOOK_SECRET", "APP_MONETA_PRICE_IDS"
                 })
        {
            Assert.Contains(name, failure.Message);
        }
    }

    [Theory]
    [InlineData("http://moneta.example.com")]
    [InlineData("moneta.example.com")]
    [InlineData("ftp://moneta.example.com")]
    [InlineData("https://moneta.example.com/?env=test")]
    [InlineData("https://moneta.example.com/#top")]
    public void GivenABaseAddressNotHttpsOrWithAQuery_WhenTheAppRegisters_ThenStartUpNamesTheSetting(string value)
    {
        // Given (AF-02)
        var settings = Settings();
        settings["APP_MONETA_BASE_URL"] = value;

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_BASE_URL", failure.Message);
    }

    [Theory]
    [InlineData("http://localhost:5080", "http://localhost:5080/api/v1/")]
    [InlineData("https://moneta.example.com/billing/", "https://moneta.example.com/billing/api/v1/")]
    public void GivenALocalOrNestedBaseAddress_WhenTheAppRegisters_ThenTheAppApiSitsUnderIt(string value,
        string expected)
    {
        // Given
        var settings = Settings();
        settings["APP_MONETA_BASE_URL"] = value;

        // When
        var (services, _) = Register(settings);

        // Then
        var client = services.GetRequiredService<IHttpClientFactory>()
            .CreateClient(MonetaBillingRegistration.HttpClientName);
        Assert.Equal(new Uri(expected), client.BaseAddress);
    }

    [Theory]
    [InlineData("bW9uZXRhLXRlc3Qtc2VjcmV0")]
    [InlineData("whsec_====")]
    [InlineData("whsec_not base64!")]
    [InlineData("sk_test_bW9uZXRh")]
    public void GivenAWebhookSecretNotInTheStandardForm_WhenTheAppRegisters_ThenStartUpNamesItAndNotItsValue(
        string value)
    {
        // Given (AF-03)
        var settings = Settings();
        settings["APP_MONETA_WEBHOOK_SECRET"] = value;

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_WEBHOOK_SECRET", failure.Message);
        Assert.DoesNotContain(value, failure.Message);
    }

    [Fact]
    public void GivenAWebhookSecretWithNoKeyAfterItsPrefix_WhenTheAppRegisters_ThenStartUpNamesIt()
    {
        // Given (AF-03)
        var settings = Settings();
        settings["APP_MONETA_WEBHOOK_SECRET"] = "whsec_";

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_WEBHOOK_SECRET", failure.Message);
    }

    [Theory]
    [InlineData("pro")]
    [InlineData("pro:a:b:c")]
    [InlineData("pro::b")]
    public void GivenAMalformedPriceMap_WhenTheAppRegisters_ThenStartUpNamesTheSetting(string value)
    {
        // Given (AF-04)
        var settings = Settings();
        settings["APP_MONETA_PRICE_IDS"] = value;

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_PRICE_IDS", failure.Message);
    }

    [Fact]
    public void GivenAPriceMapRepeatingAnId_WhenTheAppRegisters_ThenStartUpNamesTheRepeatedId()
    {
        // Given (AF-04, FR-RG-06)
        var settings = Settings();
        settings["APP_MONETA_PRICE_IDS"] = $"pro:{ProMonthly}:{ProYearly},ebook:{ProMonthly}";

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_PRICE_IDS", failure.Message);
        Assert.Contains(ProMonthly, failure.Message);
    }

    [Fact]
    public void GivenAPriceMapRepeatingACode_WhenTheAppRegisters_ThenStartUpNamesTheSetting()
    {
        // Given (AF-04)
        var settings = Settings();
        settings["APP_MONETA_PRICE_IDS"] = $"pro:{ProMonthly}:{ProYearly},pro:{Ebook}";

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_PRICE_IDS", failure.Message);
    }

    [Fact]
    public void GivenThePlanCodesAndAMapLackingOne_WhenTheAppRegisters_ThenStartUpNamesTheMissingCode()
    {
        // Given (AF-05, FR-RG-07)
        var options = new MonetaRegistrationOptions { PlanCodes = ["pro", "team"] };

        // When
        var failure = Fails(Settings(), options);

        // Then
        Assert.Contains("'team'", failure.Message);
    }

    [Fact]
    public void GivenThePlanCodesTheMapHolds_WhenTheAppRegisters_ThenItSucceeds()
    {
        // Given
        var options = new MonetaRegistrationOptions { PlanCodes = ["pro"] };

        // When
        var (services, _) = Register(Settings(), options);

        // Then
        Assert.Equal("moneta", services.GetRequiredService<IBillingProvider>().Name);
    }

    [Theory]
    [InlineData("launch")]
    [InlineData("launch:LAUNCH10,launch:OTHER")]
    [InlineData("launch:LAUNCH10,spring:LAUNCH10")]
    public void GivenAMalformedOrRepeatingCouponMap_WhenTheAppRegisters_ThenStartUpNamesTheSetting(string value)
    {
        // Given (AF-06, FR-RG-08)
        var settings = Settings();
        settings["APP_MONETA_COUPON_IDS"] = value;

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains("APP_MONETA_COUPON_IDS", failure.Message);
    }

    [Theory]
    [InlineData("APP_MONETA_SUCCESS_URL", "http://app.example.com/done")]
    [InlineData("APP_MONETA_CANCEL_URL", "/billing")]
    [InlineData("APP_MONETA_RETURN_URL", "javascript:alert(1)")]
    public void GivenAMalformedReturnAddress_WhenTheAppRegisters_ThenStartUpNamesTheSetting(string name,
        string value)
    {
        // Given (AF-07, FR-RG-09)
        var settings = Settings();
        settings[name] = value;

        // When
        var failure = Fails(settings);

        // Then
        Assert.Contains(name, failure.Message);
    }

    [Fact]
    public void GivenALocalReturnAddressWithAQuery_WhenTheAppRegisters_ThenItIsKept()
    {
        // Given
        var settings = Settings();
        settings["APP_MONETA_SUCCESS_URL"] = "http://localhost:3000/done?from=moneta";

        // When
        var (services, _) = Register(settings);

        // Then
        Assert.Equal(new Uri("http://localhost:3000/done?from=moneta"),
            services.GetRequiredService<MonetaOptions>().SuccessUrl);
    }

    [Fact]
    public void GivenTheAppsProofOptions_WhenTheAppRegisters_ThenTheProviderSignsWithThem()
    {
        // Given (FR-RG-12)
        var proof = new ReferenceProofOptions { ReferenceField = "app_ref", ProofField = "app_ref_proof" };

        // When
        var (services, _) = Register(Settings(), new MonetaRegistrationOptions { ProofOptions = proof });

        // Then
        Assert.Same(proof, ((MonetaBillingProvider)services.GetRequiredService<IBillingProvider>()).ProofOptions);
    }

    [Fact]
    public void GivenNoProofOptions_WhenTheAppRegisters_ThenTheLibrarysDefaultsAreUsed()
    {
        // When
        var (services, _) = Register(Settings());

        // Then
        Assert.Same(ReferenceProofOptions.Default,
            ((MonetaBillingProvider)services.GetRequiredService<IBillingProvider>()).ProofOptions);
    }
}
