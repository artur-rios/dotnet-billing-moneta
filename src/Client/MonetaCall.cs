namespace ArturRios.Billing.Moneta.Client;

/// <summary>One request to Moneta's App API.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The path under <c>/api/v1/</c>, with its real ids, such as <c>checkouts/3f…</c>.</param>
/// <param name="Template">The path with its ids named, such as <c>/checkouts/{id}</c>: the only form ever logged.</param>
/// <param name="Body">The JSON body, if any.</param>
/// <param name="IdempotencyKey">The app's key, on a writing request only (FR-HT-02).</param>
internal sealed record MonetaCall(
    HttpMethod Method,
    string Path,
    string Template,
    object? Body = null,
    string? IdempotencyKey = null);
