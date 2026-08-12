namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// The units this service quotes energy prices in.
/// </summary>
/// <remarks>
/// Named constants rather than literals because these strings are part of the published contract:
/// a consumer formatting or comparing a price reads them, so a typo in one of them is a contract
/// break rather than a cosmetic slip. They are shared by the mapping, the fake and the tests so
/// that all three cannot drift apart.
/// </remarks>
internal static class EnergyUnits
{
    /// <summary>The unit electricity is quoted per: kilowatt-hour.</summary>
    internal const string Electricity = "kWh";

    /// <summary>The unit gas is quoted per: cubic metre.</summary>
    internal const string Gas = "m³";
}
