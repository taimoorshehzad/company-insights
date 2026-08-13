using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Services;

/// <summary>
/// Turns the company register's records into the flattened contract this API publishes.
/// </summary>
/// <remarks>
/// The translation lives here rather than in the endpoint so that the endpoint has nothing to do
/// but choose a status code, and rather than in the client so that the client stays a faithful
/// picture of the wire format. Upstream failures are not caught: they are already the right
/// exceptions, and the global handler turns them into status codes.
/// </remarks>
internal sealed class CompanyService : ICompanyService
{
    /// <summary>
    /// Names the integration on the one exception this class raises itself.
    /// </summary>
    private const string IntegrationName = "Kvk";

    private readonly IKvkClient _kvkClient;

    /// <summary>
    /// Initialises the service.
    /// </summary>
    /// <param name="kvkClient">The client that reads the register.</param>
    public CompanyService(IKvkClient kvkClient) => _kvkClient = kvkClient;

    /// <inheritdoc />
    public async Task<CompanyDto?> GetCompanyAsync(
        string kvkNumber,
        CancellationToken cancellationToken)
    {
        var company = await _kvkClient.GetCompanyAsync(kvkNumber, cancellationToken);

        if (company is null)
        {
            return null;
        }

        // The client rejects a register record with no name as unusable, so arriving here without
        // one means the client broke its own contract. Saying so is better than writing null into a
        // field the published contract declares non-nullable, which would hand consumers a company
        // with no name and no explanation.
        if (string.IsNullOrWhiteSpace(company.Name))
        {
            throw new UpstreamException(
                IntegrationName,
                "The company register returned a record without a name.");
        }

        return new CompanyDto
        {
            // Echoed from the request rather than read from the payload, so the response always
            // correlates with the question that was asked.
            KvkNumber = kvkNumber,
            CompanyName = company.Name,
            PostalCode = NullWhenBlank(company.Address?.PostalCode),
            City = NullWhenBlank(company.Address?.City),
            Industry = NullWhenBlank(company.Industry),
        };
    }

    /// <summary>
    /// Collapses an absent, empty or whitespace-only upstream value to null.
    /// </summary>
    /// <param name="value">The value as the register supplied it.</param>
    /// <returns>The value, or <see langword="null"/> when it carries no information.</returns>
    /// <remarks>
    /// The contract says null means not known. A blank string would satisfy the type while breaking
    /// that promise, leaving a consumer to discover for itself that <c>"   "</c> is not a city.
    /// </remarks>
    private static string? NullWhenBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
