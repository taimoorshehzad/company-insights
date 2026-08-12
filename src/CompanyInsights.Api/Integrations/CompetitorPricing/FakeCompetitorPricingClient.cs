using CompanyInsights.Api.ErrorHandling;
using CompanyInsights.Api.Integrations.Kvk;
using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// Serves competitor prices from an in-memory set so the API can be run and exercised without the
/// real pricing provider.
/// </summary>
/// <remarks>
/// <para>
/// The registration numbers are the same ones <see cref="FakeKvkClient"/> recognises, and are
/// referenced from it rather than repeated, so that a reviewer can walk both endpoints with one set
/// of inputs and the two fakes cannot drift apart.
/// </para>
/// <para>
/// The sample data is held in the provider's wire shape and run through
/// <see cref="CompetitorPriceMapper"/>, the same code the HTTP client uses. Items that cannot be
/// interpreted are therefore dropped here by the real rule rather than simply omitted from a
/// pre-built answer, which is what makes the behaviour visible when the API is exercised by hand.
/// </para>
/// <list type="table">
///   <listheader>
///     <term>KVK number</term>
///     <description>Outcome</description>
///   </listheader>
///   <item>
///     <term>68142297</term>
///     <description>
///       Three items in the provider's record, two quotes in the response. Electricity is quoted
///       per kWh and gas per m³; a third item for district heating carries neither price field, so
///       the mapping drops it and logs the reason. Its absence from the response is the point.
///     </description>
///   </item>
///   <item>
///     <term>74036518</term>
///     <description>
///       No pricing, returned as null. This company exists in the register, so the pair of
///       endpoints disagree about it on purpose: one answers, the other reports nothing held.
///     </description>
///   </item>
///   <item>
///     <term>00000404</term>
///     <description>No pricing, returned as null.</description>
///   </item>
///   <item>
///     <term>00000500</term>
///     <description>An <see cref="UpstreamException"/>, as though the provider had errored.</description>
///   </item>
///   <item>
///     <term>00000504</term>
///     <description>
///       A pause, then an <see cref="UpstreamTimeoutException"/>. Any other number returns null.
///     </description>
///   </item>
/// </list>
/// <para>
/// The prices are invented and do not reflect any real tariff.
/// </para>
/// </remarks>
internal sealed class FakeCompetitorPricingClient : ICompetitorPricingClient
{
    private const string IntegrationName = "CompetitorPricing";

    /// <summary>
    /// How long the slow lookup stalls before failing. See <see cref="FakeKvkClient"/> for why the
    /// fake raises the timeout itself rather than waiting to be cut off.
    /// </summary>
    private static readonly TimeSpan SlowResponseDelay = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The records the provider would return, in its own wire shape rather than this API's.
    /// </summary>
    private static readonly Dictionary<string, IReadOnlyList<CompetitorPricingItem>> ProviderRecords =
        new()
        {
            [FakeKvkClient.PopulatedCompanyKvkNumber] =
            [
                new CompetitorPricingItem
                {
                    Product = "Electricity",
                    Currency = "EUR",
                    PricePerKwh = 0.2847m,
                },
                new CompetitorPricingItem
                {
                    Product = "Gas",
                    Currency = "EUR",
                    PricePerM3 = 1.3562m,
                },

                // Neither price field is set, so the mapping has nothing to say what the number
                // would have measured and drops the item. Present here on purpose: it is the only
                // way the drop is observable from outside the tests.
                new CompetitorPricingItem
                {
                    Product = "District heating",
                    Currency = "EUR",
                },
            ],
        };

    private readonly ILogger<FakeCompetitorPricingClient> _logger;

    /// <summary>
    /// Initialises the fake.
    /// </summary>
    /// <param name="logger">
    /// Passed to the mapping, so a dropped item is reported here exactly as it would be in
    /// production.
    /// </param>
    public FakeCompetitorPricingClient(ILogger<FakeCompetitorPricingClient> logger) =>
        _logger = logger;

    /// <inheritdoc />
    public async Task<CompetitorPricesDto?> GetPricingAsync(
        string kvkNumber,
        CancellationToken cancellationToken)
    {
        switch (kvkNumber)
        {
            case FakeKvkClient.UpstreamErrorKvkNumber:
                throw new UpstreamException(
                    IntegrationName,
                    "The pricing provider returned status 500.");

            case FakeKvkClient.TimeoutKvkNumber:
                // Honours the token so that a caller who gives up during the stall gets their own
                // cancellation, exactly as the real client would behave.
                await Task.Delay(SlowResponseDelay, cancellationToken);
                throw new UpstreamTimeoutException(
                    IntegrationName,
                    "The pricing provider did not respond in time.");

            default:
                if (!ProviderRecords.TryGetValue(kvkNumber, out var items))
                {
                    return null;
                }

                return new CompetitorPricesDto
                {
                    KvkNumber = kvkNumber,
                    Prices = CompetitorPriceMapper.MapPrices(items, kvkNumber, _logger),
                };
        }
    }
}
