namespace CompanyInsights.Api.Models;

/// <summary>
/// The competitor energy prices held for one company.
/// </summary>
/// <remarks>
/// Property names serialise to camelCase via the web JSON defaults, as with the rest of the
/// contract.
/// </remarks>
public sealed record CompetitorPricesDto
{
    /// <summary>
    /// The eight-digit Dutch Chamber of Commerce registration number the prices were looked up by,
    /// echoed back so a response can be correlated with its request.
    /// </summary>
    public required string KvkNumber { get; init; }

    /// <summary>
    /// The quotes held for the company, one per energy product. Empty when the company is known to
    /// the pricing provider but has no product this API recognises — an absent company is a 404
    /// instead, so an empty list and a missing company are distinguishable.
    /// </summary>
    public required IReadOnlyList<CompetitorPriceDto> Prices { get; init; }
}
