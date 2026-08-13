using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Models;
using Polly.Timeout;

namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// Reads competitor energy prices from the pricing provider over HTTP.
/// </summary>
/// <remarks>
/// Registered as a typed client, so the <see cref="HttpClient"/> handed in already carries the base
/// address from <see cref="Configuration.CompetitorPricingOptions"/> and sits behind the standard
/// resilience pipeline.
/// </remarks>
internal sealed class CompetitorPricingHttpClient : ICompetitorPricingClient
{
    /// <summary>
    /// Names this integration on the exceptions it raises, so logs can be grouped by dependency.
    /// </summary>
    private const string IntegrationName = "CompetitorPricing";

    private readonly HttpClient _httpClient;
    private readonly ILogger<CompetitorPricingHttpClient> _logger;

    /// <summary>
    /// Initialises the client.
    /// </summary>
    /// <param name="httpClient">The configured typed client for the pricing provider.</param>
    /// <param name="logger">Records the outcome of each lookup and every dropped price item.</param>
    public CompetitorPricingHttpClient(
        HttpClient httpClient,
        ILogger<CompetitorPricingHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<CompetitorPricesDto?> GetPricingAsync(
        string kvkNumber,
        CancellationToken cancellationToken)
    {
        // The number travels as a query parameter here, not a path segment as it does for the
        // company register. Escaping matters more for that reason: an unescaped value could
        // introduce a second parameter rather than merely producing a wrong path.
        var requestUri = $"pricing?kvk={Uri.EscapeDataString(kvkNumber)}";

        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                _logger.LogInformation(
                    "Pricing provider holds no record for KVK number {KvkNumber}.",
                    kvkNumber);
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Pricing provider returned status {StatusCode} for KVK number {KvkNumber}.",
                    (int)response.StatusCode,
                    kvkNumber);

                throw new UpstreamException(
                    IntegrationName,
                    $"The pricing provider returned status {(int)response.StatusCode}.");
            }

            var payload = await response.Content
                .ReadFromJsonAsync<CompetitorPricingResponse>(cancellationToken);

            // companyId is the only field that identifies the record as belonging to anyone. A null
            // payload here means the body was the literal JSON null rather than an object.
            if (payload is null || string.IsNullOrWhiteSpace(payload.CompanyId))
            {
                _logger.LogWarning(
                    "Pricing provider returned a record without a companyId for KVK number "
                    + "{KvkNumber}.",
                    kvkNumber);

                throw new UpstreamException(
                    IntegrationName,
                    "The pricing provider returned a record without a companyId.");
            }

            // An absent prices array is not a failure: the provider knows the company but is
            // quoting nothing for it, which is a real answer and distinct from the 404 above.
            var prices = CompetitorPriceMapper.MapPrices(payload.Prices, kvkNumber, _logger);

            _logger.LogInformation(
                "Pricing provider returned {PriceCount} usable price(s) for KVK number {KvkNumber}.",
                prices.Count,
                kvkNumber);

            // The requested number is echoed rather than the provider's companyId. They denote the
            // same company, but only the requested one is guaranteed to match what the caller asked
            // about, and correlating the response with the request is what the field is for.
            return new CompetitorPricesDto { KvkNumber = kvkNumber, Prices = prices };
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The token passed in is still live, so nobody asked us to stop; the cancellation came
            // from a timeout inside the client. Had the caller cancelled, this filter would decline
            // the exception and let it propagate untouched.
            _logger.LogWarning("Pricing provider timed out for KVK number {KvkNumber}.", kvkNumber);

            throw new UpstreamTimeoutException(
                IntegrationName,
                "The pricing provider did not respond in time.",
                exception);
        }
        catch (TimeoutRejectedException exception)
        {
            // The resilience pipeline's total-request timeout surfaces as a Polly exception rather
            // than as cancellation, so it needs catching separately from the case above.
            _logger.LogWarning(
                "Pricing provider exceeded its total request timeout for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamTimeoutException(
                IntegrationName,
                "The pricing provider did not respond in time.",
                exception);
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(
                exception,
                "Pricing provider could not be reached for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamException(
                IntegrationName,
                "The pricing provider could not be reached.",
                exception);
        }
        catch (JsonException exception)
        {
            // Logged without the payload: it is upstream data of unknown shape and may carry
            // details that do not belong in this service's logs.
            _logger.LogWarning(
                exception,
                "Pricing provider returned malformed JSON for KVK number {KvkNumber}.",
                kvkNumber);

            throw new UpstreamException(
                IntegrationName,
                "The pricing provider returned a response that could not be parsed.",
                exception);
        }
    }
}
