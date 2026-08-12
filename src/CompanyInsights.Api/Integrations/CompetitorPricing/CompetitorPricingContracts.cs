namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// The pricing provider's response as it arrives on the wire.
/// </summary>
/// <remarks>
/// Mirrors the upstream payload without reshaping it, for the same reason as the company register
/// contracts: the translation into <see cref="Models.CompetitorPricesDto"/> stays an explicit step.
/// Members are nullable because the payload is not under this service's control.
/// </remarks>
internal sealed record CompetitorPricingResponse
{
    /// <summary>
    /// The company the quotes belong to. The provider calls this <c>companyId</c> and populates it
    /// with the Chamber of Commerce number, so it is the same identifier the API was called with
    /// under a different name.
    /// </summary>
    public string? CompanyId { get; init; }

    /// <summary>The quotes held for the company, one per energy product.</summary>
    public IReadOnlyList<CompetitorPricingItem>? Prices { get; init; }
}

/// <summary>
/// A single quote in a <see cref="CompetitorPricingResponse"/>, mirroring the wire format.
/// </summary>
/// <remarks>
/// The provider does not carry the unit as a field. Instead it varies the price property name by
/// product type — electricity arrives as <c>pricePerKwh</c>, gas as <c>pricePerM3</c> — which is
/// why both properties exist and both are nullable. Exactly one is expected to be populated on any
/// given item; an item with neither is a product this service has no unit mapping for, and an item
/// with both is a contract violation upstream.
/// </remarks>
internal sealed record CompetitorPricingItem
{
    /// <summary>The energy product the quote applies to.</summary>
    public string? Product { get; init; }

    /// <summary>The ISO 4217 code the amount is denominated in.</summary>
    public string? Currency { get; init; }

    /// <summary>
    /// The price per kilowatt-hour, populated for electricity products only. Decimal so the
    /// provider's quoted value survives without floating-point representation error.
    /// </summary>
    public decimal? PricePerKwh { get; init; }

    /// <summary>
    /// The price per cubic metre, populated for gas products only.
    /// </summary>
    public decimal? PricePerM3 { get; init; }
}
