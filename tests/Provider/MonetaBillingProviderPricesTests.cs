using System.Net;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Provider;

/// <summary>UC-10: the app reads what its plans and products cost (FR-PP-03 – FR-PP-07).</summary>
[Trait("Category", "Unit")]
public sealed class MonetaBillingProviderPricesTests
{
    private const string Path = "/api/v1/products";
    private const string Unmapped = "9f9f9f9f-0000-4000-8000-000000000009";

    private static object Amount(string currency, object amount) => new { currency, amount };

    private static object PriceOf(string id, string? interval, params object[] amounts) => new
    {
        id,
        productId = "p",
        amounts,
        interval,
        trialDays = (int?)null,
        perSeat = false
    };

    private static object Product(string name, string kind, params object[] prices) => new
    {
        id = "p-" + name,
        name,
        description = (string?)null,
        kind,
        prices
    };

    private static object[] Catalogue(params object[] extraProPrices) =>
    [
        Product("Pro", "Plan",
            [
                PriceOf(ProMonthly, "Month", Amount("BRL", 4_990L), Amount("USD", 990L)),
                PriceOf(ProYearly, "Year", Amount("BRL", 49_900L)),
                .. extraProPrices
            ]),
        Product("Ebook", "OneOff", PriceOf(Ebook, null, Amount("brl", 2_990L)))
    ];

    private static MonetaTestProvider Answering(object products)
    {
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, HttpStatusCode.OK, MonetaPayloads.Ok(products));

        return test;
    }

    private static Task<BillingResult<IReadOnlyList<Price>>> ReadAsync(MonetaTestProvider test) =>
        test.Provider.GetPricesAsync(TestContext.Current.CancellationToken);

    [Fact]
    public async Task GivenEveryMappedPriceListed_WhenTheAppReadsPrices_ThenEachIsReportedWithItsAmounts()
    {
        // Given
        var test = Answering(Catalogue(PriceOf(Unmapped, "Month", Amount("BRL", 1L))));

        // When
        var result = await ReadAsync(test);

        // Then (steps 2 to 4, AF-01)
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        var prices = result.Value!.OrderBy(price => price.Code).ThenBy(price => price.Cycle).ToList();
        Assert.Equal(3, prices.Count);
        Assert.Equal(("ebook", null), (prices[0].Code, prices[0].Cycle));
        Assert.Equal(("BRL", 2_990L), (Assert.Single(prices[0].Amounts).CurrencyCode, prices[0].Amounts[0].Amount));
        Assert.Equal(("pro", BillingCycles.Monthly), (prices[1].Code, prices[1].Cycle));
        Assert.Equal([("BRL", 4_990L), ("USD", 990L)],
            prices[1].Amounts.Select(amount => (amount.CurrencyCode, amount.Amount)).OrderBy(pair => pair.Item1));
        Assert.Equal(("pro", BillingCycles.Yearly), (prices[2].Code, prices[2].Cycle));
        var request = Assert.Single(test.Handler.Requests);
        Assert.Equal((HttpMethod.Get, Path), (request.Method, request.Path));
        Assert.Empty(test.Logs.Lines);
    }

    [Fact]
    public async Task GivenAMappedPriceNotListed_WhenTheAppReadsPrices_ThenItIsLeftOut()
    {
        // Given (AF-02): the ebook's price was archived. FR-PP-06 also asks to log its code, which needs the core's
        // PlanMap to list its ids; ArturRios.Billing 0.3.0 cannot.
        var test = Answering(new object[]
        {
            Product("Pro", "Plan", PriceOf(ProMonthly, "Month", Amount("BRL", 4_990L)),
                PriceOf(ProYearly, "Year", Amount("BRL", 49_900L)))
        });

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Ok, result.Outcome);
        Assert.DoesNotContain(result.Value!, price => price.Code == "ebook");
        Assert.Equal(2, result.Value!.Count);
    }

    public static TheoryData<object> UnreadableAmounts => new()
    {
        Array.Empty<object>(),
        new object[] { Amount("BRL", -1L) },
        new object[] { Amount("REAL", 100L) },
        new object[] { Amount("", 100L) },
        new object[] { Amount("BRL", "lots") },
        new object[] { Amount("BRL", 1L), Amount("brl", 2L) },
        new object[] { new { currency = "BRL" } }
    };

    [Theory]
    [MemberData(nameof(UnreadableAmounts))]
    public async Task GivenAMappedPriceWhoseAmountsCannotBeRead_WhenTheAppReadsPrices_ThenTheWholeReadIsUnavailable(
        object amounts)
    {
        // Given (AF-03)
        var test = Answering(new object[]
        {
            Product("Pro", "Plan", new { id = ProMonthly, productId = "p", amounts, interval = "Month" })
        });

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
        Assert.Contains("/products", test.Logged);
    }

    [Fact]
    public async Task GivenAnUnmappedPriceWhoseAmountsCannotBeRead_WhenTheAppReadsPrices_ThenItIsIgnored()
    {
        // Given: only the app's own prices must be readable
        var test = Answering(Catalogue(PriceOf(Unmapped, "Month")));

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Ok, 3), (result.Outcome, result.Value!.Count));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("[{\"id\":\"p\",\"prices\":null}]")]
    public async Task GivenACatalogueWithoutPrices_WhenTheAppReadsPrices_ThenMappedPricesAreLeftOut(string data)
    {
        // Given
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, HttpStatusCode.OK,
            $"{{\"success\":true,\"errors\":[],\"messages\":[],\"data\":{data}}}");

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal((BillingOutcomes.Ok, 0), (result.Outcome, result.Value!.Count));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task GivenMonetaFailingOrRefusing_WhenTheAppReadsPrices_ThenItIsNotOk(HttpStatusCode status)
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.Answer(HttpMethod.Get, Path, status, MonetaPayloads.Refused("moneta.unauthorized"));

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.NotEqual(BillingOutcomes.Ok, result.Outcome);
    }

    [Fact]
    public async Task GivenATimeout_WhenTheAppReadsPrices_ThenItIsUnavailable()
    {
        // Given (AF-04)
        var test = Create();
        test.Handler.AnswerTimeout(HttpMethod.Get, Path);

        // When
        var result = await ReadAsync(test);

        // Then
        Assert.Equal(BillingOutcomes.Unavailable, result.Outcome);
    }
}
