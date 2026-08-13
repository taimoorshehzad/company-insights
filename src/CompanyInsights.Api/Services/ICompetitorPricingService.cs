using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Services;

/// <summary>
/// Answers competitor pricing lookups in the vocabulary this API publishes.
/// </summary>
/// <remarks>
/// Internal for the same reason as <see cref="ICompanyService"/>: it is built from an internal
/// client interface and is only ever used by the endpoints in this assembly.
/// </remarks>
internal interface ICompetitorPricingService
{
    /// <summary>
    /// Looks up the competitor prices held for one company.
    /// </summary>
    /// <param name="kvkNumber">A registration number already known to be well formed.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller abandons the request.</param>
    /// <returns>
    /// The prices, or <see langword="null"/> when the provider holds no record for the company. A
    /// record with an empty price list is a different answer from null and is passed on as such.
    /// </returns>
    /// <exception cref="ErrorHandling.UpstreamTimeoutException">
    /// The provider did not answer in time. Raised by the client and left alone here.
    /// </exception>
    /// <exception cref="ErrorHandling.UpstreamException">
    /// The provider failed or returned something unusable. Raised by the client and left alone here.
    /// </exception>
    Task<CompetitorPricesDto?> GetPricingAsync(string kvkNumber, CancellationToken cancellationToken);
}
