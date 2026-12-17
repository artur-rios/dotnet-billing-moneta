namespace ArturRios.Billing.Moneta.Registration;

/// <summary>The rules every setting is checked by, whether read from the app's settings or given ready.</summary>
internal static class MonetaSettingRules
{
    private const string SecretPrefix = "whsec_";

    /// <summary>The form an address must have, for a message.</summary>
    public const string AddressForm = "an absolute https address, or http on localhost";

    /// <summary>
    ///     Whether <paramref name="value" /> is an absolute <c>https</c> address, or <c>http</c> on localhost; with
    ///     <paramref name="bare" />, also with no query or fragment.
    /// </summary>
    public static bool IsAddress(Uri? value, bool bare) =>
        value is { IsAbsoluteUri: true } &&
        (value.Scheme == Uri.UriSchemeHttps || (value.Scheme == Uri.UriSchemeHttp && value.IsLoopback)) &&
        (!bare || (value.Query.Length == 0 && value.Fragment.Length == 0));

    /// <summary>Whether <paramref name="value" /> is a Standard Webhooks secret: <c>whsec_</c> followed by base64.</summary>
    public static bool IsWebhookSecret(string? value)
    {
        if (value is null || !value.StartsWith(SecretPrefix, StringComparison.Ordinal) ||
            value.Length == SecretPrefix.Length)
        {
            return false;
        }

        var encoded = value[SecretPrefix.Length..];

        return Convert.TryFromBase64String(encoded, new byte[encoded.Length], out _);
    }

    /// <summary>The base64-decoded key of a secret <see cref="IsWebhookSecret" /> accepts.</summary>
    public static byte[] WebhookKey(string secret) => Convert.FromBase64String(secret[SecretPrefix.Length..]);

    /// <summary>
    ///     Fails start-up unless the price map holds a monthly price for every plan code the app has.
    /// </summary>
    public static void RequirePlans(PlanMap prices, IReadOnlyCollection<string>? planCodes, string settingName)
    {
        var lacking = (planCodes ?? []).Where(code => prices.IdFor(code, BillingCycles.Monthly) is null ||
                                                      prices.IdFor(code, BillingCycles.Yearly) is null)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (lacking.Count > 0)
        {
            throw new InvalidOperationException(
                $"The setting {settingName} does not match the app's plan codes: it lacks the plan codes " +
                $"{string.Join(", ", lacking.Select(code => $"'{code}'"))}.");
        }
    }

    /// <summary>Checks ready options, naming each option that breaks a rule and never a value.</summary>
    public static void Check(MonetaOptions options, IReadOnlyCollection<string>? planCodes)
    {
        ArgumentNullException.ThrowIfNull(options);
        var faults = new List<string>();

        if (!IsAddress(options.BaseUrl, bare: true))
        {
            faults.Add($"{nameof(MonetaOptions.BaseUrl)} must be {AddressForm}, with no query or fragment");
        }

        if (string.IsNullOrWhiteSpace(options.ApiKey))
        {
            faults.Add($"{nameof(MonetaOptions.ApiKey)} is required");
        }

        if (!IsWebhookSecret(options.WebhookSecret))
        {
            faults.Add($"{nameof(MonetaOptions.WebhookSecret)} must be whsec_ followed by base64");
        }

        if (options.Prices is null)
        {
            faults.Add($"{nameof(MonetaOptions.Prices)} is required");
        }

        if (options.Coupons is null)
        {
            faults.Add($"{nameof(MonetaOptions.Coupons)} must be set, empty when the app has no coupons");
        }

        foreach (var (name, value) in new[]
                 {
                     (nameof(MonetaOptions.SuccessUrl), options.SuccessUrl),
                     (nameof(MonetaOptions.CancelUrl), options.CancelUrl),
                     (nameof(MonetaOptions.ReturnUrl), options.ReturnUrl)
                 })
        {
            if (value is not null && !IsAddress(value, bare: false))
            {
                faults.Add($"{name} must be {AddressForm}");
            }
        }

        if (faults.Count > 0)
        {
            throw new InvalidOperationException($"The Moneta options are invalid: {string.Join("; ", faults)}.");
        }

        RequirePlans(options.Prices!, planCodes, nameof(MonetaOptions.Prices));
    }
}
