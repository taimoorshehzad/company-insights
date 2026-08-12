namespace CompanyInsights.Api.Models;

/// <summary>
/// A single competitor price quote for one energy product.
/// </summary>
/// <remarks>
/// Property names serialise to camelCase via the web JSON defaults, as with the rest of the
/// contract.
/// </remarks>
public sealed record CompetitorPriceDto
{
    /// <summary>
    /// The energy product the quote applies to, for example electricity or gas.
    /// </summary>
    public required string Product { get; init; }

    /// <summary>
    /// The price for one <see cref="Unit"/> of <see cref="Product"/>, expressed in
    /// <see cref="Currency"/>. Decimal rather than a floating-point type so that the value the
    /// provider quoted survives the round trip without representation error.
    /// </summary>
    public required decimal Price { get; init; }

    /// <summary>
    /// The unit <see cref="Price"/> is quoted per — <c>kWh</c> for electricity, <c>m³</c> for gas.
    /// </summary>
    /// <remarks>
    /// Products are quoted in different units, so the number on its own is neither renderable nor
    /// comparable: 0.34 per kWh and 0.34 per m³ are different offers. Carrying the unit alongside
    /// the value keeps that distinction in the payload instead of leaving consumers to infer it
    /// from the product name.
    /// </remarks>
    public required string Unit { get; init; }

    /// <summary>
    /// The ISO 4217 code of the currency <see cref="Price"/> is denominated in, for example
    /// <c>EUR</c>.
    /// </summary>
    /// <remarks>
    /// Stated explicitly for the same reason as <see cref="Unit"/>: an amount with no currency
    /// cannot be formatted for display or compared against another quote. It is carried per price
    /// rather than per response because nothing guarantees a provider quotes every product in the
    /// same currency.
    /// </remarks>
    public required string Currency { get; init; }
}
