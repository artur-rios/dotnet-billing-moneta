namespace ArturRios.Billing.Moneta.Client;

/// <summary>The answer of <c>POST /customers/{id}/session-links</c>: the address that opens the customer area once.</summary>
internal sealed record MonetaSessionLink
{
    public string? Url { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
}

/// <summary>The body of <c>POST /customers/{id}/session-links</c>; a null return address is not sent.</summary>
internal sealed record MonetaSessionLinkRequest(string? ReturnUrl);
