using System.Net;
using System.Text.Json;

namespace ArturRios.Billing.Moneta.Tests.Support;

/// <summary>Subscription answers and calls shared by UC-05 to UC-08's tests.</summary>
internal static class SubscriptionTestSupport
{
    public const string SubscriptionPath = $"{MonetaTestProvider.SubscriptionsPath}/{MonetaPayloads.SubscriptionId}";
    public const string ChangePath = $"{SubscriptionPath}/change";
    public const string CancelPath = $"{SubscriptionPath}/cancel";

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A provider whose Moneta answers <paramref name="path" /> with a subscription.</summary>
    public static MonetaTestProvider Answering(HttpMethod method, string path, string state = "Active")
    {
        var test = MonetaTestProvider.Create();
        test.Handler.Answer(method, path, HttpStatusCode.OK, MonetaPayloads.Ok(MonetaPayloads.Subscription(state)));

        return test;
    }

    public static JsonElement Body(MonetaTestProvider test) =>
        JsonDocument.Parse(Assert.Single(test.Handler.Requests).Body!).RootElement;
}
