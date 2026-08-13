using CompanyInsights.Api.Integrations.CompetitorPricing;
using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Services;

/// <summary>
/// Answers competitor pricing lookups for the endpoints.
/// </summary>
/// <remarks>
/// <para>
/// This service deliberately does no mapping. The unit and currency mapping lives in
/// <see cref="CompetitorPriceMapper"/>, below the client interface, so that
/// <see cref="CompetitorPricingHttpClient"/> and <see cref="FakeCompetitorPricingClient"/> run one
/// shared code path over their respective data. Lifting that mapping up to here would give the fake
/// nothing to exercise, and the rule that drops an uninterpretable price item would stop being
/// observable anywhere but the tests. It stays where it is.
/// </para>
/// <para>
/// What remains is a seam rather than a transformation: the endpoint depends on a service like its
/// counterpart does, and anything this lookup later needs to combine or decide has an obvious place
/// to go. Passing the call through unchanged is the honest implementation of that today.
/// </para>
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
