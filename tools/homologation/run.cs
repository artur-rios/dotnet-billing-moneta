#:sdk Microsoft.NET.Sdk.Web
#:project ../../src/ArturRios.Billing.Moneta.csproj
#:property PublishAot=false

// The by-hand homologation run of CONTRIBUTING.md: it drives the package, as an app would, against Moneta's
// homologation environment, and reads the webhooks Moneta sends it through a tunnel. Never production.
//
//   cloudflared tunnel --url http://localhost:4243     # in one terminal: prints the https://….trycloudflare.com address
//   dotnet run tools/homologation/run.cs               # in another, with the HML_* variables set
//
// It reads, from the environment: HML_MONETA_API_KEY and HML_MONETA_WEBHOOK_SECRET (the integration's), HML_PUBLIC_URL
// (the tunnel's address), HML_PLAN_MONTHLY_PRICE_ID, HML_PLAN_YEARLY_PRICE_ID and HML_PRODUCT_PRICE_ID (Moneta's price
// ids), and optionally HML_MONETA_BASE_URL (homologation's API by default), HML_CUSTOMER_EMAIL and HML_PORT (4243).
// It builds the package's price map and return addresses from them, and never prints a key or a secret.

using System.Text.Json;
using ArturRios.Billing;
using ArturRios.Billing.Moneta.Registration;

const string Prefix = "HML";
const string Plan = "plan";
const string Product = "product";
const string DefaultBaseUrl = "https://moneta-api-hml.techcraftsmen.net";

string? Env(string name) => Environment.GetEnvironmentVariable($"{Prefix}_{name}") is { Length: > 0 } value
    ? value.Trim()
    : null;

var missing = new[]
    {
        "MONETA_API_KEY", "MONETA_WEBHOOK_SECRET", "PUBLIC_URL", "PLAN_MONTHLY_PRICE_ID", "PLAN_YEARLY_PRICE_ID",
        "PRODUCT_PRICE_ID"
    }
    .Where(name => Env(name) is null).Select(name => $"{Prefix}_{name}").ToList();
if (missing.Count > 0)
{
    Console.Error.WriteLine($"Set {string.Join(", ", missing)}. CONTRIBUTING.md's homologation run says where each comes from.");
    return 2;
}

var baseUrl = Env("MONETA_BASE_URL") ?? DefaultBaseUrl;
if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) ||
    !(baseUri.Host.EndsWith("-hml.techcraftsmen.net", StringComparison.OrdinalIgnoreCase) ||
      baseUri.Host.EndsWith("-dev.techcraftsmen.net", StringComparison.OrdinalIgnoreCase) || baseUri.IsLoopback))
{
    Console.Error.WriteLine($"{Prefix}_MONETA_BASE_URL must be Moneta's homologation (or development) API: this run never " +
                            "uses production.");
    return 2;
}

if (!Uri.TryCreate(Env("PUBLIC_URL")!.TrimEnd('/'), UriKind.Absolute, out var publicUri) ||
    publicUri.Scheme != Uri.UriSchemeHttps)
{
    Console.Error.WriteLine($"{Prefix}_PUBLIC_URL must be the tunnel's https address.");
    return 2;
}

var publicUrl = publicUri.AbsoluteUri.TrimEnd('/');
var port = int.TryParse(Env("PORT"), out var chosen) ? chosen : 4243;
var email = Env("CUSTOMER_EMAIL");

// The settings the package reads, as an app would set them under its prefix.
var settings = new Dictionary<string, string>
{
    [$"{Prefix}_MONETA_BASE_URL"] = baseUrl,
    [$"{Prefix}_MONETA_API_KEY"] = Env("MONETA_API_KEY")!,
    [$"{Prefix}_MONETA_WEBHOOK_SECRET"] = Env("MONETA_WEBHOOK_SECRET")!,
    [$"{Prefix}_MONETA_PRICE_IDS"] =
        $"{Plan}:{Env("PLAN_MONTHLY_PRICE_ID")}:{Env("PLAN_YEARLY_PRICE_ID")},{Product}:{Env("PRODUCT_PRICE_ID")}",
    [$"{Prefix}_MONETA_SUCCESS_URL"] = $"{publicUrl}/success",
    [$"{Prefix}_MONETA_CANCEL_URL"] = $"{publicUrl}/cancel",
    [$"{Prefix}_MONETA_RETURN_URL"] = $"{publicUrl}/return"
};

var builder = WebApplication.CreateSlimBuilder();
builder.WebHost.ConfigureKestrel(kestrel => kestrel.ListenLocalhost(port));
builder.Logging.ClearProviders().AddSimpleConsole(console => console.SingleLine = true)
    .AddFilter("Microsoft", LogLevel.Warning);
try
{
    builder.Services.AddMonetaBilling(name => settings.GetValueOrDefault(name), Prefix,
        new MonetaRegistrationOptions { PlanCodes = [Plan] });
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine($"The package refused the settings: {exception.Message}");
    return 2;
}

var app = builder.Build();
var billing = app.Services.GetRequiredService<IBillingProvider>();

var events = new List<BillingProviderEvent>();
var refusedWebhooks = 0;

app.MapGet("/healthz", () => "ok");
app.MapGet("/success", () => "Paid. Go back to the terminal and press Enter.");
app.MapGet("/cancel", () => "You left the checkout. Go back to the terminal and press Enter.");
app.MapGet("/return", () => "Moneta's customer area links back here.");
app.MapFallback((HttpRequest request) =>
{
    Console.WriteLine($"      {request.Method} {request.Path} answered 404: is the integration's webhook endpoint missing " +
                      "/webhook, or another run's address?");
    return Results.NotFound();
});
app.MapPost("/webhook", async (HttpRequest request) =>
{
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    var reading = billing.ReadWebhook(WebhookHeaders.From(request.Headers), body, DateTimeOffset.UtcNow);
    var type = TypeOf(body);
    switch (reading)
    {
        case WebhookReading.Event { BillingEvent: var read }:
            lock (events)
            {
                events.Add(read);
            }

            Console.WriteLine($"      webhook {type}: read{Describe(read)}");
            return Results.Ok();
        case WebhookReading.Unreadable:
            Console.WriteLine($"      webhook {type}: signed, but unreadable");
            Interlocked.Increment(ref refusedWebhooks);
            return Results.Ok();
        default:
            Console.WriteLine($"      webhook {type}: refused (signature, timestamp or secret)");
            Interlocked.Increment(ref refusedWebhooks);
            return Results.BadRequest();
    }
});

await app.StartAsync();

var results = new List<(string Check, bool Passed, string Detail)>();
void Check(string check, bool passed, string detail)
{
    results.Add((check, passed, detail));
    Console.WriteLine($"{(passed ? "PASS" : "FAIL")}  {check}: {detail}");
}

var run = Guid.NewGuid().ToString("N")[..8];
var next = 0;
string Reference() => $"hml-{run}-{++next}";
string Key() => $"hml-{run}-key-{++next}";
var cancel = CancellationToken.None;

Console.WriteLine($"Reading webhooks at {publicUrl}/webhook (localhost:{port}); Moneta at {baseUri.Host}; run {run}.");

// 1. The tunnel reaches this script, so Moneta's deliveries can.
using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) })
{
    string answer;
    try
    {
        answer = await http.GetStringAsync($"{publicUrl}/healthz");
    }
    catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
    {
        answer = exception.Message;
    }

    Check("the public address reaches this script", answer == "ok", answer == "ok" ? publicUri.Host : answer);
}

// 2. The prices, in each currency Moneta sells them in.
var prices = await billing.GetPricesAsync(cancel);
Check("the prices", prices is { Outcome: BillingOutcomes.Ok, Value: { } list } &&
                    list.Any(price => price is { Code: Plan, Cycle: BillingCycles.Monthly }) &&
                    list.Any(price => price is { Code: Plan, Cycle: BillingCycles.Yearly }) &&
                    list.Any(price => price is { Code: Product, Cycle: null }) &&
                    list.All(price => price.Amounts.Count > 0),
    prices.Value is { } shown
        ? string.Join("; ", shown.Select(price =>
            $"{price.Code}{(price.Cycle is { } cycle ? $"/{cycle}" : "")} {string.Join(" ", price.Amounts.Select(amount => $"{amount.Amount} {amount.CurrencyCode}"))}"))
        : Outcome(prices));

// 3. A subscription checkout, paid by hand, read back, and its subscription read from the webhooks.
var subscriptionReference = Reference();
var subscriptionCheckout = await PayAsync("a subscription checkout",
    CheckoutRequest.ForSubscription(Plan, BillingCycles.Monthly, subscriptionReference, CheckoutStyles.Hosted,
        customerEmail: email));
var created = subscriptionCheckout is null
    ? null
    : await WaitForAsync(read => read.Subscription?.Reference == subscriptionReference);
Check("the subscription's webhook", created?.Subscription is
    {
        PlanCode: Plan, Cycle: BillingCycles.Monthly, State: SubscriptionStates.Active or SubscriptionStates.Trialing
    }, created is null ? "no subscription.* event carried the reference" : $"{created.EventType}{Describe(created)}");
var subscription = created?.Subscription;
if (subscriptionCheckout is not null)
{
    var paidEvent = await WaitForAsync(read => read.EventType == "checkout.paid" && read.Purchase is null);
    Check("the subscription checkout's checkout.paid", paidEvent is not null,
        paidEvent is null ? "not read" : "read, with neither a subscription nor a purchase, as documented");
}

// 4. A one-off checkout, paid by hand, read back, and read from its checkout.paid as a purchase.
var purchaseReference = Reference();
var purchaseCheckout = await PayAsync("a one-off checkout",
    CheckoutRequest.ForPurchase(Product, purchaseReference, CheckoutStyles.Hosted, customerEmail: email));
var purchased = purchaseCheckout is null
    ? null
    : await WaitForAsync(read => read.Purchase?.Reference == purchaseReference);
Check("the purchase's webhook", purchased?.Purchase is { ProductCode: Product, Quantity: 1, Amount: > 0 },
    purchased is null ? "no checkout.paid carried the reference" : $"{purchased.EventType}{Describe(purchased)}");

// 5. A checkout canceled before anyone pays it.
var leftReference = Reference();
var left = await billing.CreateCheckoutAsync(
    CheckoutRequest.ForPurchase(Product, leftReference, CheckoutStyles.Hosted, customerEmail: email), Key(), cancel);
Check("a checkout to cancel", left is { Outcome: BillingOutcomes.Ok, Value.Url: not null }, Outcome(left));
if (left.Value is { } leftSession)
{
    var canceled = await billing.CancelCheckoutAsync(leftSession.Id, Key(), cancel);
    Check("the checkout canceled", canceled.Value?.State == CheckoutCancellationStates.Canceled, Outcome(canceled));
    var again = await billing.CancelCheckoutAsync(leftSession.Id, Key(), cancel);
    Check("the checkout canceled again", again.Outcome == BillingOutcomes.Ok, Outcome(again));
    var state = await billing.GetCheckoutStateAsync(leftSession.Id, cancel);
    Check("the canceled checkout read back", state.Value?.State == CheckoutStates.Canceled, Outcome(state));
    var canceledEvent = await WaitForAsync(read => read.EventType == "checkout.canceled");
    Check("checkout.canceled", canceledEvent is not null, canceledEvent is null ? "not read" : "read");
}

// 6. The subscription: read, the customer area, a plan change, then canceled at period end and at once.
if (subscription is not null)
{
    var state = await billing.GetSubscriptionStateAsync(subscription.Id, cancel);
    Check("the subscription read back", state.Value == SubscriptionCancellationStates.NotCanceled, Outcome(state));

    if (subscription.CustomerId is { } customerId)
    {
        var portal = await billing.CreatePortalSessionAsync(customerId, subscription.Id, cancel);
        Check("a customer area link", portal is { Outcome: BillingOutcomes.Ok, Value.Scheme: "https" },
            portal.Value is { } link ? $"a link at {link.Host}" : Outcome(portal));
    }
    else
    {
        Check("a customer area link", false, "the subscription's webhook carried no customer id");
    }

    var since = Count();
    var changed = await billing.ChangePlanAsync(subscription.Id, Plan, BillingCycles.Yearly, Key(), cancel);
    Check("a change to the yearly cycle", changed.Outcome == BillingOutcomes.Ok, Outcome(changed));
    if (changed.Value)
    {
        var yearly = await WaitForAsync(read => read.Subscription is { Cycle: BillingCycles.Yearly } s &&
                                                s.Id == subscription.Id, since);
        Check("the change's webhook", yearly is not null,
            yearly is null ? "no subscription.* event showed the yearly cycle" : $"{yearly.EventType}{Describe(yearly)}");
    }

    since = Count();
    var atEnd = await billing.CancelSubscriptionAsync(subscription.Id, SubscriptionCancellationTimings.AtPeriodEnd,
        Key(), cancel);
    Check("a cancellation at period end", atEnd is { Outcome: BillingOutcomes.Ok, Value: true }, Outcome(atEnd));
    var scheduled = await WaitForAsync(read => read.Subscription is { CancelsAtPeriodEnd: true } s &&
                                               s.Id == subscription.Id, since);
    Check("the scheduled cancellation's webhook", scheduled is not null,
        scheduled is null ? "no subscription.* event showed it" : $"{scheduled.EventType}{Describe(scheduled)}");

    since = Count();
    var now = await billing.CancelSubscriptionAsync(subscription.Id, SubscriptionCancellationTimings.Immediately,
        Key(), cancel);
    Check("a cancellation at once", now is { Outcome: BillingOutcomes.Ok, Value: true }, Outcome(now));
    var ended = await billing.GetSubscriptionStateAsync(subscription.Id, cancel);
    Check("the canceled subscription read back", ended.Value == SubscriptionCancellationStates.Canceled, Outcome(ended));
    var canceledEvent = await WaitForAsync(read => read.Subscription is { State: SubscriptionStates.Canceled } s &&
                                                   s.Id == subscription.Id, since);
    Check("subscription.canceled", canceledEvent is not null,
        canceledEvent is null ? "not read" : $"{canceledEvent.EventType}{Describe(canceledEvent)}");
}
else
{
    Check("the subscription's operations", false, "skipped: no subscription was read from the webhooks");
}

// 7. Webhooks: every one Moneta sent was read.
await Task.Delay(TimeSpan.FromSeconds(5));
lock (events)
{
    Console.WriteLine("Webhooks read:");
    foreach (var group in events.GroupBy(read => read.EventType))
    {
        Console.WriteLine($"      {group.Key} x{group.Count()}");
    }

    Check("webhooks", refusedWebhooks == 0 && events.Count > 0,
        $"{events.Count} read, {refusedWebhooks} refused or unreadable");
}

await app.StopAsync();

var failed = results.Count(result => !result.Passed);
Console.WriteLine();
Console.WriteLine($"{results.Count - failed} of {results.Count} checks passed (run {run}).");
return failed == 0 ? 0 : 1;

// Opens a checkout, has the person pay it in the browser, and reads it back until Moneta has it as paid.
async Task<CheckoutSession?> PayAsync(string name, CheckoutRequest request)
{
    var opened = await billing.CreateCheckoutAsync(request, Key(), cancel);
    Check(name, opened is { Outcome: BillingOutcomes.Ok, Value.Url: not null }, Outcome(opened));
    if (opened.Value is not { Url: { } url } session)
    {
        return null;
    }

    Console.WriteLine($"      Open {url} and pay with the card 4242 4242 4242 4242, any future date and any CVC.");
    Console.WriteLine("      Press Enter once Moneta has sent you to the success page.");
    Console.ReadLine();

    BillingResult<CheckoutStatus> state = await billing.GetCheckoutStateAsync(session.Id, cancel);
    for (var attempt = 0; attempt < 30 && state.Value?.State is CheckoutStates.Open or CheckoutStates.Processing; attempt++)
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        state = await billing.GetCheckoutStateAsync(session.Id, cancel);
    }

    Check($"{name} read back as paid", state.Value?.State == CheckoutStates.Paid, Outcome(state));
    return session;
}

// Waits up to 90 seconds for a webhook read after the first `since` ones that matches.
async Task<BillingProviderEvent?> WaitForAsync(Func<BillingProviderEvent, bool> match, int since = 0)
{
    for (var waited = 0; waited < 90; waited++)
    {
        lock (events)
        {
            if (events.Skip(since).LastOrDefault(match) is { } found)
            {
                return found;
            }
        }

        await Task.Delay(TimeSpan.FromSeconds(1));
    }

    return null;
}

int Count()
{
    lock (events)
    {
        return events.Count;
    }
}

static string Outcome<T>(BillingResult<T> result) => result.Outcome switch
{
    BillingOutcomes.Ok => $"Ok with {result.Value}",
    BillingOutcomes.Rejected => $"Rejected with {result.ErrorCode}",
    _ => "Unavailable"
};

static string Describe(BillingProviderEvent read) => read switch
{
    { Subscription: { } s } =>
        $" as subscription {s.Id}: {s.State} ({s.RawStatus}), {s.PlanCode}/{s.Cycle} x{s.Quantity}" +
        $"{(s.CancelsAtPeriodEnd ? ", canceling at period end" : "")}, reference {s.Reference ?? "none"}",
    { Purchase: { } p } =>
        $" as purchase {p.Id}: {p.ProductCode} x{p.Quantity}, {p.Amount} {p.CurrencyCode}, reference {p.Reference ?? "none"}",
    _ => ""
};

static string TypeOf(string body)
{
    try
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
            ? type.GetString()!
            : "(no type)";
    }
    catch (JsonException)
    {
        return "(not JSON)";
    }
}
