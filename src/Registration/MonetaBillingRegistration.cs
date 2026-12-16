using System.Net.Http.Headers;
using ArturRios.Billing.Moneta.Provider;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace ArturRios.Billing.Moneta.Registration;

/// <summary>Registers Moneta as the app's <see cref="IBillingProvider" /> (UC-01).</summary>
public static class MonetaBillingRegistration
{
    /// <summary>
    ///     The name of the <see cref="IHttpClientFactory" /> client every Moneta call goes through; a test configures its
    ///     primary handler by this name.
    /// </summary>
    public const string HttpClientName = "ArturRios.Billing.Moneta";

    /// <summary>The category the package logs failed Moneta calls under.</summary>
    public const string LogCategory = "ArturRios.Billing.Moneta";

    private const string BaseUrl = "MONETA_BASE_URL";
    private const string ApiKey = "MONETA_API_KEY";
    private const string WebhookSecret = "MONETA_WEBHOOK_SECRET";
    private const string PriceIds = "MONETA_PRICE_IDS";
    private const string CouponIds = "MONETA_COUPON_IDS";
    private const string SuccessUrl = "MONETA_SUCCESS_URL";
    private const string CancelUrl = "MONETA_CANCEL_URL";
    private const string ReturnUrl = "MONETA_RETURN_URL";

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(15);

    /// <summary>
    ///     Reads the <c>{prefix}_MONETA_*</c> settings, checks them, and registers <see cref="MonetaBillingProvider" /> as
    ///     <see cref="IBillingProvider" />. Nothing is sent to Moneta.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="read">Reads a setting by its full name, such as <see cref="Environment.GetEnvironmentVariable(string)" />.</param>
    /// <param name="prefix">The app's own setting prefix, such as <c>MYAPP</c>.</param>
    /// <param name="options">The app's plan codes and reference proof options, if any.</param>
    /// <returns>The services, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    ///     A setting is missing or malformed: the message names every missing setting, or the malformed one, and never a
    ///     value.
    /// </exception>
    public static IServiceCollection AddMonetaBilling(this IServiceCollection services, Func<string, string?> read,
        string prefix, MonetaRegistrationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = new PrefixedSettings(read, prefix);
        var registration = options ?? new MonetaRegistrationOptions();

        var missing = new[] { BaseUrl, ApiKey, WebhookSecret, PriceIds }
            .Where(name => settings.Optional(name) is null)
            .Select(settings.FullName)
            .ToList();

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"The settings {string.Join(", ", missing)} are required and are not set.");
        }

        var baseUrl = Address(settings, BaseUrl, bare: true) ??
                      throw settings.Invalid(BaseUrl, $"{MonetaSettingRules.AddressForm}, with no query or fragment");

        if (!MonetaSettingRules.IsWebhookSecret(settings.Required(WebhookSecret)))
        {
            throw settings.Invalid(WebhookSecret, "whsec_ followed by base64");
        }

        var prices = PlanMap.Parse(settings.Required(PriceIds), settings.FullName(PriceIds));
        MonetaSettingRules.RequirePlans(prices, registration.PlanCodes, settings.FullName(PriceIds));

        return services.AddMoneta(new MonetaOptions
        {
            BaseUrl = baseUrl,
            ApiKey = settings.Required(ApiKey),
            WebhookSecret = settings.Required(WebhookSecret),
            Prices = prices,
            Coupons = CouponMap.Parse(settings.Optional(CouponIds), settings.FullName(CouponIds)),
            SuccessUrl = OptionalAddress(settings, SuccessUrl),
            CancelUrl = OptionalAddress(settings, CancelUrl),
            ReturnUrl = OptionalAddress(settings, ReturnUrl)
        }, registration);
    }

    /// <summary>
    ///     Checks ready options by the rules the settings follow, and registers <see cref="MonetaBillingProvider" /> as
    ///     <see cref="IBillingProvider" />. Nothing is sent to Moneta.
    /// </summary>
    /// <param name="services">The app's services.</param>
    /// <param name="options">The options to register.</param>
    /// <param name="registration">The app's plan codes and reference proof options, if any.</param>
    /// <returns>The services, for chaining.</returns>
    /// <exception cref="InvalidOperationException">An option breaks a rule: the message names it and never a value.</exception>
    public static IServiceCollection AddMonetaBilling(this IServiceCollection services, MonetaOptions options,
        MonetaRegistrationOptions? registration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        registration ??= new MonetaRegistrationOptions();
        MonetaSettingRules.Check(options, registration.PlanCodes);

        return services.AddMoneta(options, registration);
    }

    private static IServiceCollection AddMoneta(this IServiceCollection services, MonetaOptions options,
        MonetaRegistrationOptions registration)
    {
        var root = options.BaseUrl.AbsoluteUri.EndsWith('/') ? options.BaseUrl.AbsoluteUri : $"{options.BaseUrl}/";

        services.AddSingleton(options);
        services.AddHttpClient(HttpClientName, client =>
            {
                client.BaseAddress = new Uri(new Uri(root), "api/v1/");
                client.Timeout = s_timeout;
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
            })
            .RemoveAllLoggers();
        services.AddSingleton<IBillingProvider>(provider => new MonetaBillingProvider(options,
            registration.ProofOptions, provider.GetRequiredService<IHttpClientFactory>(),
            (provider.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance).CreateLogger(LogCategory)));

        return services;
    }

    private static Uri? Address(PrefixedSettings settings, string name, bool bare) =>
        Uri.TryCreate(settings.Optional(name), UriKind.Absolute, out var value) &&
        MonetaSettingRules.IsAddress(value, bare)
            ? value
            : null;

    private static Uri? OptionalAddress(PrefixedSettings settings, string name) =>
        settings.Optional(name) is null
            ? null
            : Address(settings, name, bare: false) ?? throw settings.Invalid(name, MonetaSettingRules.AddressForm);
}
