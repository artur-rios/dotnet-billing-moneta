using System.Text.Json;
using ArturRios.Billing.Moneta.Tests.Support;
using static ArturRios.Billing.Moneta.Tests.Support.MonetaTestProvider;

namespace ArturRios.Billing.Moneta.Tests.Webhooks;

/// <summary>UC-11 AF-01: only Moneta's own signed and timely requests are read (FR-WH-01 – FR-WH-07).</summary>
[Trait("Category", "Unit")]
public sealed class StandardWebhookSignatureTests
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly MonetaSigner s_signer = new(Secret);

    private static readonly string s_body = JsonSerializer.Serialize(new
    {
        id = "evt-1",
        type = "bill.paid",
        createdAt = "2026-12-16T11:59:00Z",
        data = new { id = "b" }
    });

    private static WebhookReading Read(IReadOnlyDictionary<string, string> headers, string? body = null,
        DateTimeOffset? now = null) => Create().Provider.ReadWebhook(headers, body ?? s_body, now ?? s_now);

    private static Dictionary<string, string> Signed(DateTimeOffset? at = null) =>
        s_signer.Sign(s_body, at ?? s_now, "evt-1");

    [Fact]
    public void GivenHeadersInAnyCase_WhenTheRequestIsRead_ThenItIsAuthentic()
    {
        // Given (FR-WH-01)
        var headers = Signed().ToDictionary(header => header.Key.ToUpperInvariant(), header => header.Value);

        // When / Then
        Assert.IsType<WebhookReading.Event>(Read(headers));
    }

    [Theory]
    [InlineData("webhook-id")]
    [InlineData("webhook-timestamp")]
    [InlineData("webhook-signature")]
    public void GivenAMissingHeader_WhenTheRequestIsRead_ThenItIsInvalid(string name)
    {
        // Given (FR-WH-02)
        var headers = Signed();
        headers.Remove(name);

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Theory]
    [InlineData("1765886400.5")]
    [InlineData("-1765886400")]
    [InlineData("soon")]
    [InlineData("99999999999999999999")]
    [InlineData("")]
    public void GivenATimestampNotWholeUnixSeconds_WhenTheRequestIsRead_ThenItIsInvalid(string timestamp)
    {
        // Given (FR-WH-03)
        var headers = Signed();
        headers["webhook-timestamp"] = timestamp;

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Theory]
    [InlineData(-300, true)]
    [InlineData(300, true)]
    [InlineData(-301, false)]
    [InlineData(301, false)]
    public void GivenATimestampNearTheTolerance_WhenTheRequestIsRead_ThenOnlyOneWithin5MinutesIsAuthentic(
        int seconds, bool authentic)
    {
        // Given (FR-WH-04)
        var headers = Signed(s_now.AddSeconds(seconds));

        // When
        var reading = Read(headers);

        // Then
        Assert.Equal(authentic, reading is WebhookReading.Event);
    }

    [Fact]
    public void GivenAWrongSignature_WhenTheRequestIsRead_ThenItIsInvalid()
    {
        // Given (FR-WH-05)
        var headers = new MonetaSigner("whsec_b3RoZXItc2VjcmV0").Sign(s_body, s_now, "evt-1");

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Fact]
    public void GivenABodyChangedAfterSigning_WhenTheRequestIsRead_ThenItIsInvalid()
    {
        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(Signed(), s_body.Replace("bill.paid", "bill.void")));
    }

    [Fact]
    public void GivenAnIdOtherThanTheSignedOne_WhenTheRequestIsRead_ThenItIsInvalid()
    {
        // Given
        var headers = Signed();
        headers["webhook-id"] = "evt-2";

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Fact]
    public void GivenSeveralSignaturesOneMatching_WhenTheRequestIsRead_ThenItIsAuthentic()
    {
        // Given (FR-WH-06: a rotated secret, and a signature of another version)
        var headers = Signed();
        var old = new MonetaSigner("whsec_b3RoZXItc2VjcmV0").Sign(s_body, s_now, "evt-1")["webhook-signature"];
        headers["webhook-signature"] = $"v2,abc {old} {headers["webhook-signature"]}";

        // When / Then
        Assert.IsType<WebhookReading.Event>(Read(headers));
    }

    [Fact]
    public void GivenTheMatchingSignatureUnderAnotherVersion_WhenTheRequestIsRead_ThenItIsInvalid()
    {
        // Given
        var headers = Signed();
        headers["webhook-signature"] = headers["webhook-signature"].Replace("v1,", "v2,");

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v1,")]
    [InlineData("v1,not*base64")]
    [InlineData(",,,")]
    [InlineData("   ")]
    public void GivenAMalformedSignatureHeader_WhenTheRequestIsRead_ThenItIsInvalidAndNothingThrows(string value)
    {
        // Given (FR-WH-07)
        var headers = Signed();
        headers["webhook-signature"] = value;

        // When / Then
        Assert.IsType<WebhookReading.Invalid>(Read(headers));
    }

    [Fact]
    public void GivenAFastClockOnMonetasSide_WhenTheRequestIsReadWithTheGivenNow_ThenTheSystemClockIsNotUsed()
    {
        // Given (NFR-07): signed far from the real clock, but at the time given
        var at = new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var headers = s_signer.Sign(s_body, at, "evt-1");

        // When / Then
        Assert.IsType<WebhookReading.Event>(Read(headers, now: at));
    }
}
