using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Services;

/// <summary>
/// Answers competitor pricing lookups for the endpoints.
/// </summary>
/// <remarks>
/// This service does no mapping. The unit and currency mapping lives in
/// <see cref="CompetitorPriceMapper"/>, below the client interface, so that
/// <see cref="CompetitorPricingHttpClient"/> and <see cref="FakeCompetitorPricingClient"/> run one
/// shared code path over their respective data. Lifting it up to here would give the fake nothing
/// to exercise, and the rule that drops an uninterpretable price item would stop being observable
/// outside the tests. What remains is a seam rather than a transformation.
/// </remarks>
internal sealed class CompetitorPricingService : ICompetitorPricingService
{
    private readonly ICompetitorPricingClient _pricingClient;

    /// <summary>
    /// Initialises the service.
    /// </summary>
    /// <param name="pricingClient">The client that reads the pricing provider.</param>
    public CompetitorPricingService(ICompetitorPricingClient pricingClient) =>
        _pricingClient = pricingClient;

    /// <inheritdoc />
    public Task<CompetitorPricesDto?> GetPricingAsync(
        string kvkNumber,
        CancellationToken cancellationToken) =>
        _pricingClient.GetPricingAsync(kvkNumber, cancellationToken);
}
