using CompanyInsights.Api.ErrorHandling;

namespace CompanyInsights.Api.Integrations.Kvk;

/// <summary>
/// Serves company lookups from an in-memory set so the API can be run and exercised without the
/// real register.
/// </summary>
/// <remarks>
/// <para>
/// Which registration number produces which outcome:
/// </para>
/// <list type="table">
///   <listheader>
///     <term>KVK number</term>
///     <description>Outcome</description>
///   </listheader>
///   <item>
///     <term>68142297</term>
///     <description>A company, with every field populated.</description>
///   </item>
///   <item>
///     <term>74036518</term>
///     <description>A second company, so callers can tell one result from another.</description>
///   </item>
///   <item>
///     <term>00000404</term>
///     <description>No company, returned as null. The normal not-found outcome.</description>
///   </item>
///   <item>
///     <term>00000500</term>
///     <description>An <see cref="UpstreamException"/>, as though the register had errored.</description>
///   </item>
///   <item>
///     <term>00000504</term>
///     <description>
///       A pause, then an <see cref="UpstreamTimeoutException"/>. Any other number behaves as
///       not-found.
///     </description>
///   </item>
/// </list>
/// <para>
/// The three failure numbers deliberately end in the HTTP status each one produces, so a developer
/// exercising the API by hand can pick the outcome they want without consulting this file.
/// </para>
/// <para>
/// The companies are invented. Their names, streets, postal codes and registration numbers do not
/// refer to real businesses.
/// </para>
/// </remarks>
internal sealed class FakeKvkClient : IKvkClient
{
    /// <summary>A registration number that resolves to a fully populated company.</summary>
    internal const string PopulatedCompanyKvkNumber = "68142297";

    /// <summary>A second registration number that resolves to a different company.</summary>
    internal const string SecondCompanyKvkNumber = "74036518";

    // These three numbers are reserved so that every status the API can return is reachable
    // through the fakes: 404, 502 and 504 each have a number that produces it. The endpoint tests
    // rely on that, and so does anyone exercising the API by hand. All three are valid eight-digit
    // values on purpose — a number that failed validation would be answered with a 400 and would
    // never reach the client at all, testing the validator instead of the mapping.

    /// <summary>A registration number no company is registered under.</summary>
    internal const string NotFoundKvkNumber = "00000404";

    /// <summary>A registration number whose lookup fails as though the register had errored.</summary>
    internal const string UpstreamErrorKvkNumber = "00000500";

    /// <summary>A registration number whose lookup times out.</summary>
    internal const string TimeoutKvkNumber = "00000504";

    private const string IntegrationName = "Kvk";

    /// <summary>
    /// How long the slow lookup stalls before failing.
    /// </summary>
    /// <remarks>
    /// Long enough to be noticeable when calling the API by hand, short enough that a test crossing
    /// this path costs no real time. The fake does not sit behind the resilience pipeline, so
    /// nothing would cut a genuinely long wait short — it raises the timeout itself instead, which
    /// reproduces what a caller observes without making them wait for it.
    /// </remarks>
    private static readonly TimeSpan SlowResponseDelay = TimeSpan.FromMilliseconds(500);

    private static readonly Dictionary<string, KvkCompanyResponse> Companies = new()
    {
        [PopulatedCompanyKvkNumber] = new KvkCompanyResponse
        {
            KvkNumber = PopulatedCompanyKvkNumber,
            Name = "Zonnestroom Vermeer B.V.",
            Industry = "Generation of electricity from solar cells",
            Address = new KvkAddress
            {
                Street = "Ravelijnstraat",
                HouseNumber = "14",
                PostalCode = "3512 JK",
                City = "Utrecht",
            },
        },
        [SecondCompanyKvkNumber] = new KvkCompanyResponse
        {
            KvkNumber = SecondCompanyKvkNumber,
            Name = "Bakkerij De Gouden Korenaar B.V.",
            Industry = "Manufacture of bread, pastry and fresh cakes",
            Address = new KvkAddress
            {
                Street = "Meidoornsingel",
                HouseNumber = "8B",
                PostalCode = "7411 GD",
                City = "Deventer",
            },
        },
    };

    /// <inheritdoc />
    public async Task<KvkCompanyResponse?> GetCompanyAsync(
        string kvkNumber,
        CancellationToken cancellationToken)
    {
        switch (kvkNumber)
        {
            case UpstreamErrorKvkNumber:
                throw new UpstreamException(
                    IntegrationName,
                    "The company register returned status 500.");

            case TimeoutKvkNumber:
                // Honours the token so that a caller who gives up during the stall gets their own
                // cancellation, exactly as the real client would behave.
                await Task.Delay(SlowResponseDelay, cancellationToken);
                throw new UpstreamTimeoutException(
                    IntegrationName,
                    "The company register did not respond in time.");

            default:
                return Companies.GetValueOrDefault(kvkNumber);
        }
    }
}
