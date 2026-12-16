using System.Net;
using System.Text.Json;
using ArturRios.Billing.Testing;

namespace ArturRios.Billing.Moneta.Tests.Support;

/// <summary>
///     Moneta's App API, stubbed for the conformance kit: every request the provider under test makes reaches
///     <see cref="Handler" />, which knows nothing of Moneta; this class turns the kit's neutral answers into Moneta's
///     routes and <c>DataOutput</c> bodies. Each use case adds the routes of its operations.
/// </summary>
public sealed class MonetaStub : IBillingProviderStub
{
    private const string Root = "/api/v1";

    /// <summary>The handler the provider's typed client sends through; it never opens a connection.</summary>
    public ProgrammableHttpHandler Handler { get; } = new();

    /// <inheritdoc />
    public IReadOnlyList<StubCall> Calls => [.. Handler.Requests.Select(Call).OfType<StubCall>()];

    /// <inheritdoc />
    public void Answer(ProviderOperations operation, StubAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var (method, path, data) = operation switch
        {
            ProviderOperations.CreateCheckout => (HttpMethod.Post, $"{Root}/checkouts",
                (object)MonetaPayloads.Checkout(answer.RawStatus ?? "Open")),
            ProviderOperations.GetCheckoutState => (HttpMethod.Get, $"{Root}/checkouts/{MonetaPayloads.CheckoutId}",
                (object)MonetaPayloads.Checkout(answer.RawStatus ?? "Open")),
            _ => throw new NotSupportedException($"The stub has no route for {operation} yet: its use case adds it.")
        };

        switch (answer.Kind)
        {
            case StubAnswerKinds.Timeout:
                Handler.AnswerTimeout(method, path);
                break;
            case StubAnswerKinds.NetworkFailure:
                Handler.AnswerNetworkFailure(method, path);
                break;
            case StubAnswerKinds.ClientError:
                Handler.Answer(method, path, HttpStatusCode.UnprocessableEntity,
                    MonetaPayloads.Refused(answer.ErrorCode!));
                break;
            case StubAnswerKinds.ServerError:
                Handler.Answer(method, path, HttpStatusCode.InternalServerError, MonetaPayloads.Refused());
                break;
            case StubAnswerKinds.NotWhatWasAsked:
                Handler.Answer(method, path, HttpStatusCode.OK, MonetaPayloads.Ok(null));
                break;
            default:
                Handler.Answer(method, path, HttpStatusCode.OK, MonetaPayloads.Ok(data));
                break;
        }
    }

    private static StubCall? Call(RecordedRequest request)
    {
        var operation = (request.Method.Method, request.Path) switch
        {
            ("POST", $"{Root}/checkouts") => ProviderOperations.CreateCheckout,
            ("GET", var path) when path.StartsWith($"{Root}/checkouts/", StringComparison.Ordinal) =>
                ProviderOperations.GetCheckoutState,
            _ => (ProviderOperations?)null
        };

        if (operation is null)
        {
            return null;
        }

        var body = request.Body is { Length: > 0 } text ? JsonDocument.Parse(text).RootElement : default;
        var metadata = body.ValueKind == JsonValueKind.Object && body.TryGetProperty("metadata", out var value)
            ? value
            : default;

        return new StubCall(operation.Value)
        {
            IdempotencyKey = request.Headers.GetValueOrDefault("Idempotency-Key"),
            CustomerEmail = Text(body, "email"),
            Reference = Text(metadata, ReferenceProofOptions.DefaultReferenceField),
            Proof = Text(metadata, ReferenceProofOptions.DefaultProofField)
        };
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
