namespace CompanyInsights.Api.Integrations.Kvk;

/// <summary>
/// Reads companies from the Dutch company register.
/// </summary>
/// <remarks>
/// Internal because it returns <see cref="KvkCompanyResponse"/>, which mirrors the upstream wire
/// format and is not part of anything this service publishes. Callers outside the integration layer
/// work with <see cref="Models.CompanyDto"/>.
/// </remarks>
internal interface IKvkClient
{
    /// <summary>
    /// Looks up a single company by its Chamber of Commerce registration number.
    /// </summary>
    /// <param name="kvkNumber">The registration number to look up.</param>
    /// <param name="cancellationToken">Cancels the lookup when the caller abandons the request.</param>
    /// <returns>
    /// The register's response, or <see langword="null"/> when the register has no company with
    /// that number. Null is a normal outcome and not an error: asking about a number that was never
    /// issued is a reasonable question with a definite answer.
    /// </returns>
    /// <exception cref="ErrorHandling.UpstreamTimeoutException">
    /// The register did not answer within the time allowed for it.
    /// </exception>
    /// <exception cref="ErrorHandling.UpstreamException">
    /// The register could not be reached, answered with an error status, or returned a payload that
    /// cannot be used.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was cancelled. Distinct from a timeout: the caller gave
    /// up, so the register is not at fault.
    /// </exception>
    Task<KvkCompanyResponse?> GetCompanyAsync(string kvkNumber, CancellationToken cancellationToken);
}
