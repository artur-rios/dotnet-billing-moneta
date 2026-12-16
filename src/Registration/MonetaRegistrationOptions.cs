namespace ArturRios.Billing.Moneta.Registration;

/// <summary>What the app adds to its settings when it registers Moneta.</summary>
public sealed record MonetaRegistrationOptions
{
    /// <summary>
    ///     The app's plan codes. When given, start-up fails unless the price map holds exactly these plans, each with a
    ///     monthly and a yearly price.
    /// </summary>
    public IReadOnlyCollection<string>? PlanCodes { get; init; }

    /// <summary>
    ///     How references are signed and verified, and the metadata fields that carry them; the library's defaults when not
    ///     set.
    /// </summary>
    public ReferenceProofOptions ProofOptions { get; init; } = ReferenceProofOptions.Default;
}
