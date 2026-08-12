using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// Reads competitor energy prices for a company from the pricing provider.
/// </summary>
/// <remarks>
/// Unlike <see cref="Kvk.IKvkClient"/>, which hands back the upstream record for a later layer to
/// translate, this client returns the published contract directly. The provider's shape needs
/// interpreting rather than merely renaming — which of two nullable price fields is populated is
/// what determines the unit — and that interpretation belongs next to the payload it depends on.
/// </remarks>
internal interface ICompetitorPricingClient
{
    /// <summary>
    /// Looks up the competitor prices held for a single company.
    /// </summary>
    /// <param name="kvkNumber">The Chamber of Commerce registration number to look up.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller abandons the request.</param>
    /// <returns>
    /// <para>
    /// The prices held for the company, or <see langword="null"/> when the provider holds no
    /// pricing record for it. Null is a normal outcome, not an error.
    /// </para>
    /// <para>
    /// A returned value with an empty <see cref="CompetitorPricesDto.Prices"/> list is a different
    /// answer from null: the provider has a record for the company but nothing in it could be
    /// quoted. That happens when the record is empty upstream, and also when every item in it was
    /// dropped for being uninterpretable.
    /// </para>
    /// </returns>
    /// <exception cref="ErrorHandling.UpstreamTimeoutException">
    /// The provider did not answer within the time allowed for it.
    /// </exception>
    /// <exception cref="ErrorHandling.UpstreamException">
    /// The provider could not be reached, answered with an error status, or returned a payload that
    /// cannot be used.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled. Distinct from a timeout: the caller gave
    /// up, so the provider is not at fault.
    /// </exception>
    Task<CompetitorPricesDto?> GetPricingAsync(string kvkNumber, CancellationToken cancellationToken);
}
