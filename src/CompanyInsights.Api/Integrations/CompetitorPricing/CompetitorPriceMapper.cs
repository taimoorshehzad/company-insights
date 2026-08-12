using CompanyInsights.Api.Models;

namespace CompanyInsights.Api.Integrations.CompetitorPricing;

/// <summary>
/// Turns the pricing provider's price items into the quotes this API publishes, dropping any it
/// cannot interpret.
/// </summary>
/// <remarks>
/// <para>
/// The provider carries no unit field. It names the price property after the product's unit
/// instead — <c>pricePerKwh</c> for electricity, <c>pricePerM3</c> for gas — so which of the two
/// nullable decimals is populated is the only thing that says what the number measures. Exactly one
/// is expected on any given item.
/// </para>
/// <para>
/// Anything else is dropped rather than defaulted, and this is the deliberate part. A missing unit
/// cannot be filled in with a guess, and a missing price cannot be filled in with zero: zero is a
/// real price, and a consumer comparing offers would read it as the cheapest one on the market. An
/// item with both decimals populated is dropped for the same reason — the two values disagree about
/// what the product is, and picking either one would be inventing an answer the provider did not
/// give. An item with no currency is dropped because an amount that cannot be denominated cannot be
/// displayed or compared, and one with no product because a price that names nothing cannot be
/// attributed to anything.
/// </para>
/// <para>
/// Every drop is logged, and each reason has wording of its own, so a log line says which rule
/// rejected the item rather than only that something was rejected.
/// </para>
/// <para>
/// This lives apart from <see cref="CompetitorPricingHttpClient"/> so that
/// <see cref="FakeCompetitorPricingClient"/> runs the same rules on its own sample data. A fake that
/// returned pre-mapped quotes would show the shape of a response without ever exercising the
/// decision that produced it.
/// </para>
/// </remarks>
internal static class CompetitorPriceMapper
{
    /// <summary>
    /// Maps every item the provider supplied, omitting the ones that cannot be interpreted.
    /// </summary>
    /// <param name="items">The provider's items, or null when it sent no array at all.</param>
    /// <param name="kvkNumber">The company being looked up, for the log lines only.</param>
    /// <param name="logger">Records one warning per dropped item.</param>
    /// <returns>
    /// The quotes that could be published. Empty when the provider quoted nothing, and equally
    /// empty when everything it quoted was dropped — from the caller's side those are the same
    /// answer, which is that there is nothing here to show.
    /// </returns>
    internal static List<CompetitorPriceDto> MapPrices(
        IEnumerable<CompetitorPricingItem>? items,
        string kvkNumber,
        ILogger logger)
    {
        var prices = new List<CompetitorPriceDto>();

        foreach (var item in items ?? [])
        {
            if (MapPrice(item, kvkNumber, logger) is { } price)
            {
                prices.Add(price);
            }
        }

        return prices;
    }

    /// <summary>
    /// Turns one provider price item into a quote this API can publish, or drops it.
    /// </summary>
    /// <param name="item">The item as it arrived from the provider.</param>
    /// <param name="kvkNumber">The company being looked up, for the log line only.</param>
    /// <param name="logger">Records a warning naming the reason when the item is dropped.</param>
    /// <returns>
    /// The mapped quote, or <see langword="null"/> when the item cannot be interpreted and should
    /// not appear in the response. See the type's remarks for why each rule drops rather than
    /// defaults.
    /// </returns>
    internal static CompetitorPriceDto? MapPrice(
        CompetitorPricingItem? item,
        string kvkNumber,
        ILogger logger)
    {
        if (item is null)
        {
            // JSON permits a null element even though the contract's element type is not nullable.
            logger.LogWarning("Dropping a null price item for KVK number {KvkNumber}.", kvkNumber);
            return null;
        }

        if (string.IsNullOrWhiteSpace(item.Product))
        {
            logger.LogWarning(
                "Dropping a price item with no product for KVK number {KvkNumber}.",
                kvkNumber);
            return null;
        }

        if (item.PricePerKwh is not null && item.PricePerM3 is not null)
        {
            logger.LogWarning(
                "Dropping price for product {Product} of KVK number {KvkNumber}: both pricePerKwh "
                + "and pricePerM3 were populated, so the unit is ambiguous.",
                item.Product,
                kvkNumber);
            return null;
        }

        decimal price;
        string unit;

        if (item.PricePerKwh is { } pricePerKwh)
        {
            price = pricePerKwh;
            unit = EnergyUnits.Electricity;
        }
        else if (item.PricePerM3 is { } pricePerM3)
        {
            price = pricePerM3;
            unit = EnergyUnits.Gas;
        }
        else
        {
            logger.LogWarning(
                "Dropping price for product {Product} of KVK number {KvkNumber}: no recognised "
                + "unit, as neither pricePerKwh nor pricePerM3 was populated.",
                item.Product,
                kvkNumber);
            return null;
        }

        if (string.IsNullOrWhiteSpace(item.Currency))
        {
            logger.LogWarning(
                "Dropping price for product {Product} of KVK number {KvkNumber}: no currency.",
                item.Product,
                kvkNumber);
            return null;
        }

        return new CompetitorPriceDto
        {
            Product = item.Product,
            Price = price,
            Unit = unit,
            Currency = item.Currency,
        };
    }
}
