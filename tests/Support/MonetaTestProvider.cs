using ArturRios.Billing.Moneta.Registration;
using ArturRios.Billing.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Moneta.Tests.Support;

/// <summary>A provider registered from test settings, sending every request to a programmable handler.</summary>
internal sealed class MonetaTestProvider
{
    public const string ApiKey = "moneta-api-key-sentinel";
    public const string Secret = "whsec_bW9uZXRhLXRlc3Qtc2VjcmV0";
    public const string ProMonthly = "0b1f6f3e-0000-4000-8000-000000000001";
    public const string ProYearly = "0b1f6f3e-0000-4000-8000-000000000002";
    public const string Ebook = "0b1f6f3e-0000-4000-8000-000000000003";
    public const string CheckoutsPath = "/api/v1/checkouts";
    public const string SubscriptionsPath = "/api/v1/subscriptions";

    private MonetaTestProvider(IBillingProvider provider, ProgrammableHttpHandler handler, LogCapture logs)
    {
        Provider = provider;
        Handler = handler;
        Logs = logs;
    }

    public IBillingProvider Provider { get; }

    public ProgrammableHttpHandler Handler { get; }

    public LogCapture Logs { get; }

    public static Dictionary<string, string?> Settings() => new()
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

    public static MonetaTestProvider Create(Dictionary<string, string?>? settings = null,
        MonetaRegistrationOptions? options = null)
    {
        var values = settings ?? Settings();
        var handler = new ProgrammableHttpHandler();
        var logs = new LogCapture();
        var services = new ServiceCollection();
        services.AddLogging(builder => builder.SetMinimumLevel(LogLevel.Trace).AddProvider(logs));
        services.AddMonetaBilling(name => values.GetValueOrDefault(name), "APP", options);
        services.AddHttpClient(MonetaBillingRegistration.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        return new MonetaTestProvider(services.BuildServiceProvider().GetRequiredService<IBillingProvider>(), handler,
            logs);
    }

    /// <summary>Every logged message and argument, for checking that nothing sensitive was written.</summary>
    public string Logged => string.Join("\n", Logs.Lines.Select(line =>
        $"{line.Message} {string.Join(" ", line.Arguments.Select(argument => argument.Value))} {line.Exception}"));
}
