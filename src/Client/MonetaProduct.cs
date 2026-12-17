namespace ArturRios.Billing.Moneta.Client;

/// <summary>A product of <c>GET /products</c>, with the prices the package reads (moneta-docs §5.11).</summary>
internal sealed record MonetaProduct
{
    public string? Id { get; init; }
    public IReadOnlyList<MonetaPrice?>? Prices { get; init; }
}

/// <summary>A price of a product: its id and one amount per currency it has.</summary>
internal sealed record MonetaPrice
{
    public string? Id { get; init; }
    public IReadOnlyList<MonetaAmount?>? Amounts { get; init; }
}

/// <summary>An amount in one currency, in its minor units.</summary>
internal sealed record MonetaAmount
{
    public string? Currency { get; init; }
    public long? Amount { get; init; }
}
