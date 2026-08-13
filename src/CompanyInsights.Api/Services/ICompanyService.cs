using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Services;

/// <summary>
/// Answers company lookups in the vocabulary this API publishes.
/// </summary>
/// <remarks>
/// Internal because it is constructed from <see cref="Integrations.Kvk.IKvkClient"/>, which is
/// internal. Nothing outside this assembly needs it: the endpoints live here too.
/// </remarks>
internal interface ICompanyService
{
    /// <summary>
    /// Looks up one company and translates it into the published contract.
    /// </summary>
    /// <param name="kvkNumber">A registration number already known to be well formed.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller abandons the request.</param>
    /// <returns>
    /// The company, or <see langword="null"/> when the register holds none with that number. Null
    /// travels all the way from the client unchanged, because "no such company" is an answer rather
    /// than a failure.
    /// </returns>
    /// <exception cref="ErrorHandling.UpstreamTimeoutException">
    /// The register did not answer in time. Raised by the client and left alone here.
    /// </exception>
    /// <exception cref="ErrorHandling.UpstreamException">
    /// The register failed or returned something unusable. Raised by the client and left alone here.
    /// </exception>
    Task<CompanyDto?> GetCompanyAsync(string kvkNumber, CancellationToken cancellationToken);
}
