using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyInsights.Api.ErrorHandling;
using Polly.Timeout;

namespace CompanyInsights.Api.Integrations.Kvk;

/// <summary>
/// Reads companies from the Dutch company register over HTTP.
/// </summary>
/// <remarks>
/// Registered as a typed client, so the <see cref="HttpClient"/> handed in already carries the base
/// address from <see cref="Configuration.KvkOptions"/> and sits behind the standard resilience
/// pipeline. This class therefore concerns itself only with turning the register's answers into
/// this service's vocabulary.
/// </remarks>
internal sealed class KvkHttpClient : IKvkClient
{
    /// <summary>
    /// Names this integration on the exceptions it raises, so logs can be grouped by dependency.
    /// </summary>
    private const string IntegrationName = "Kvk";

    private readonly HttpClient _httpClient;
    private readonly ILogger<KvkHttpClient> _logger;

    /// <summary>
    /// Initialises the client.
    /// </summary>
    /// <param name="httpClient">The configured typed client for the register.</param>
    /// <param name="logger">Records the outcome of each lookup.</param>
    public KvkHttpClient(HttpClient httpClient, ILogger<KvkHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<KvkCompanyResponse?> GetCompanyAsync(
        string kvkNumber,
        CancellationToken cancellationToken)
    {
        // Escaped even though validation upstream of here allows only digits: the escaping is what
        // makes that guarantee unnecessary to remember at this layer.
        var requestUri = $"companies/{Uri.EscapeDataString(kvkNumber)}";

        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Company register has no company for KVK number {KvkNumber}.",
                    kvkNumber);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Company register returned status {StatusCode} for KVK number {KvkNumber}.",
                    (int)response.StatusCode,
                    kvkNumber);

                throw new UpstreamException(
                    IntegrationName,
                    $"The company register returned status {(int)response.StatusCode}.");
            }

            var company = await response.Content.ReadFromJsonAsync<KvkCompanyResponse>(cancellationToken);

            // A null company here means the body was the literal JSON null rather than an object.
            // Both load-bearing fields are checked together because either one missing makes the
            // record unusable for the same reason.
            if (company is null
                || string.IsNullOrWhiteSpace(company.KvkNumber)
                || string.IsNullOrWhiteSpace(company.Name))
            {
                _logger.LogWarning(
                    "Company register returned an unusable record for KVK number {KvkNumber}: "
                    + "kvkNumber or name was absent.",
                    kvkNumber);

                throw new UpstreamException(
                    IntegrationName,
                    "The company register returned a record without a kvkNumber or name.");
            }

            _logger.LogInformation(
                "Company register returned a company for KVK number {KvkNumber}.",
                kvkNumber);

            return company;
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The token passed in is still live, so nobody asked us to stop; the cancellation came
            // from a timeout inside the client. Had the caller cancelled, this filter would decline
            // the exception and let it propagate untouched.
            _logger.LogWarning(
                "Company register timed out for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamTimeoutException(
                IntegrationName,
                "The company register did not respond in time.",
                exception);
        }
        catch (TimeoutRejectedException exception)
        {
            // The resilience pipeline's total-request timeout surfaces as a Polly exception rather
            // than as cancellation, so it needs catching separately from the case above.
            _logger.LogWarning(
                "Company register exceeded its total request timeout for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamTimeoutException(
                IntegrationName,
                "The company register did not respond in time.",
                exception);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(
                exception,
                "Company register could not be reached for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamException(
                IntegrationName,
                "The company register could not be reached.",
                exception);
        }
        catch (JsonException exception)
        {
            // Logged without the payload: it is upstream data of unknown shape and may carry
            // details that do not belong in this service's logs.
            _logger.LogWarning(
                exception,
                "Company register returned malformed JSON for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamException(
                IntegrationName,
                "The company register returned a response that could not be parsed.",
                exception);
        }
    }
}
