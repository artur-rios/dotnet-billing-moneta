using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace ArturRios.Billing.Moneta.Client;

/// <summary>
///     Moneta's App API, one call at a time: it sends the request, reads Moneta's <c>DataOutput</c> answer and turns it
///     into a <see cref="BillingResult{T}" />, never throwing for anything Moneta or the network does (FR-HT-03 –
///     FR-HT-11).
/// </summary>
/// <remarks>
///     A failed call is logged with its method, its path template, its status and Moneta's code only: never a body, a
///     real id, the key or a reference (FR-HT-09, NFR-01). It is never retried (NFR-08).
/// </remarks>
internal sealed class MonetaClient(HttpClient http, ILogger logger)
{
    /// <summary>The header that carries the app's idempotency key on a writing request (FR-HT-02).</summary>
    public const string IdempotencyHeader = "Idempotency-Key";

    /// <summary>camelCase names, unknown fields ignored, nulls left out of requests (FR-HT-11).</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    /// <summary>Sends one request to the App API and reads its answer.</summary>
    /// <param name="call">The request: method, path and its template, body and idempotency key.</param>
    /// <param name="usable">Whether the answer's <c>data</c> holds what was asked.</param>
    /// <param name="cancellationToken">The caller's token: cancelling it is the only way this throws.</param>
    /// <typeparam name="T">The shape of the answer's <c>data</c>.</typeparam>
    /// <returns>
    ///     Ok with <c>data</c>; Rejected with Moneta's first error for a 4xx other than 429; Unavailable for a 429, a 5xx,
    ///     a timeout, a network failure or a 2xx answer without usable data.
    /// </returns>
    public async Task<BillingResult<T>> SendAsync<T>(MonetaCall call, Func<T, bool> usable,
        CancellationToken cancellationToken) where T : class
    {
        using var request = new HttpRequestMessage(call.Method, call.Path);

        if (call.Body is not null)
        {
            request.Content = JsonContent.Create(call.Body, call.Body.GetType(), options: Json);
        }

        if (call.IdempotencyKey is not null)
        {
            request.Headers.TryAddWithoutValidation(IdempotencyHeader, call.IdempotencyKey);
        }

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            return Read(call, (int)response.StatusCode, text, usable);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception failure) when (failure is HttpRequestException or OperationCanceledException or IOException)
        {
            logger.LogWarning("Moneta {Method} {Path} was not answered: {Failure}", call.Method, call.Template,
                failure is OperationCanceledException ? "timeout" : "network failure");

            return BillingResult<T>.Unavailable();
        }
    }

    private BillingResult<T> Read<T>(MonetaCall call, int status, string text, Func<T, bool> usable) where T : class
    {
        var envelope = Envelope.Parse(text);

        if (status is >= 200 and < 300)
        {
            if (envelope is { Success: true, Data: { } data } && Data<T>(data) is { } value && usable(value))
            {
                return BillingResult<T>.Ok(value);
            }

            Log(call, status, null, "an answer without what was asked");

            return BillingResult<T>.Unavailable();
        }

        if (status is >= 400 and < 500 and not 429)
        {
            var code = envelope?.Errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
            Log(call, status, code, "a refusal");

            return BillingResult<T>.Rejected(code);
        }

        Log(call, status, envelope?.Errors.FirstOrDefault(), "a failure");

        return BillingResult<T>.Unavailable();
    }

    private void Log(MonetaCall call, int status, string? code, string what) =>
        logger.LogWarning("Moneta {Method} {Path} answered {Status}, {What}, with the code {Code}", call.Method,
            call.Template, status, what, code ?? "none");

    private static T? Data<T>(JsonElement data) where T : class
    {
        try
        {
            return data.Deserialize<T>(Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The <c>DataOutput</c> fields the client reads.</summary>
    private sealed record Envelope(JsonElement? Data, IReadOnlyList<string> Errors, bool Success)
    {
        /// <summary>Reads a body as a <c>DataOutput</c>: an object with a boolean <c>success</c> and a list <c>errors</c>.</summary>
        public static Envelope? Parse(string text)
        {
            try
            {
                using var document = JsonDocument.Parse(text);
                var root = document.RootElement;

                if (root.ValueKind != JsonValueKind.Object ||
                    !root.TryGetProperty("success", out var success) ||
                    success.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                    !root.TryGetProperty("errors", out var errors) || errors.ValueKind != JsonValueKind.Array)
                {
                    return null;
                }

                var data = root.TryGetProperty("data", out var value) && value.ValueKind != JsonValueKind.Null
                    ? value.Clone()
                    : (JsonElement?)null;

                return new Envelope(data,
                    [.. errors.EnumerateArray().Select(error => error.ValueKind == JsonValueKind.String ? error.GetString() ?? "" : "")],
                    success.GetBoolean());
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
